using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Notifications;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// Sends through Kavenegar's REST API, <c>sms/send</c>, from the service line (ADR 0044), and asks
/// where the messages are with <c>sms/status</c> (ADR 0054). The API key is part of every request's
/// address (<c>v1/{key}/sms/send.json</c>), so the client factory's own logging is removed where
/// this client is registered, and nothing here logs the address, the text or the answer's body,
/// which repeats the text and so the code. Never retried here: the queue decides (ADR 0054), and a
/// queued message carries its <c>localid</c>, with which Kavenegar does not send it twice.
/// </summary>
internal sealed partial class KavenegarSmsSender(
    HttpClient http,
    IOptionsMonitor<SmsOptions> options,
    ILogger<KavenegarSmsSender> logger) : ISmsSender
{
    public static readonly Uri BaseAddress = new("https://api.kavenegar.com/");

    /// <summary>Long enough for a slow answer; short enough that a stuck provider does not hold a login request.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Kavenegar's <c>return.status</c> when it took the message.</summary>
    private const int Approved = 200;

    public string Name => SmsProviders.Kavenegar;

    public async Task<SmsReceipt> SendAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        var settings = options.CurrentValue;
        var fields = new List<KeyValuePair<string, string>>
        {
            new("receptor", message.To.Value),
            new("message", SmsTexts.For(message, new SmsHosts(settings.PanelHost!, settings.AppHost!))),
        };
        if (!string.IsNullOrEmpty(settings.Kavenegar.Sender))
        {
            fields.Add(new("sender", settings.Kavenegar.Sender));
        }

        // Kavenegar's documentation: a localid it already has is not sent again, and the first
        // send's record comes back instead (ADR 0054).
        if (message.LocalId is { } localId)
        {
            fields.Add(new("localid", localId.ToString(CultureInfo.InvariantCulture)));
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, Address(settings, "sms/send.json")) { Content = new FormUrlEncodedContent(fields) };
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            return await ReadAsync(response, message.Kind, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            LogUnreachable(logger, message.Kind, exception.HttpRequestError);
            return SmsReceipt.Failed(Name, "network");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogTimedOut(logger, message.Kind, Timeout.TotalSeconds);
            return SmsReceipt.Failed(Name, "timeout");
        }
    }

    /// <summary>
    /// <c>sms/status</c> by POST, the ids separated by commas (at most 500, Kavenegar's limit; the
    /// queue asks for fewer). Kavenegar keeps a status 48 hours; an id it does not know is 100.
    /// </summary>
    public async Task<IReadOnlyList<SmsDeliveryReport>> CheckAsync(IReadOnlyCollection<string> providerMessageIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(providerMessageIds);
        if (providerMessageIds.Count == 0)
        {
            return [];
        }

        var fields = new[] { new KeyValuePair<string, string>("messageid", string.Join(',', providerMessageIds)) };
        using var request = new HttpRequestMessage(HttpMethod.Post, Address(options.CurrentValue, "sms/status.json")) { Content = new FormUrlEncodedContent(fields) };
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            var answer = await ReadAnswerAsync<StatusAnswer>(response, cancellationToken);
            var status = answer?.Return?.Status;
            if (status != Approved)
            {
                LogStatusRefused(logger, status ?? (int)response.StatusCode, status is null ? "the answer is not Kavenegar's" : Meaning(status.Value));
                return [];
            }

            return [.. (answer!.Entries ?? []).Select(entry => new SmsDeliveryReport(
                entry.MessageId.ToString(CultureInfo.InvariantCulture),
                DeliveryOf(entry.Status),
                entry.Status.ToString(CultureInfo.InvariantCulture)))];
        }
        catch (HttpRequestException exception)
        {
            LogStatusUnreachable(logger, exception.HttpRequestError);
            return [];
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogStatusUnreachable(logger, HttpRequestError.Unknown);
            return [];
        }
    }

    /// <summary>
    /// What Kavenegar's message statuses mean, from its documentation: 1 in its queue, 2 scheduled,
    /// 4 and 5 with the operator; 10 delivered; 6 failed at the operator, 11 not delivered, 13
    /// cancelled, 14 blocked by the phone's owner; 100 an id it does not know or no longer keeps.
    /// A status not listed is still on its way, and is asked about again.
    /// </summary>
    internal static SmsDelivery DeliveryOf(int status) => status switch
    {
        10 => SmsDelivery.Delivered,
        6 or 11 or 13 or 14 => SmsDelivery.NotDelivered,
        100 => SmsDelivery.Unknown,
        _ => SmsDelivery.Pending,
    };

    /// <summary>The key is part of the path: this address is never logged (ADR 0044 point 7).</summary>
    private static Uri Address(SmsOptions settings, string method) =>
        new($"v1/{Uri.EscapeDataString(settings.Kavenegar.ApiKey!)}/{method}", UriKind.Relative);

    /// <summary>
    /// Kavenegar's answer, or null for one that is not JSON or is in a character set that cannot be
    /// read (a filter's page could send one): an answer that is not Kavenegar's, never a 500.
    /// </summary>
    private static async Task<T?> ReadAnswerAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private async Task<SmsReceipt> ReadAsync(HttpResponseMessage response, string kind, CancellationToken cancellationToken)
    {
        var answer = await ReadAnswerAsync<Answer>(response, cancellationToken);
        var status = answer?.Return?.Status;
        if (status is null)
        {
            var failure = string.Create(CultureInfo.InvariantCulture, $"http_{(int)response.StatusCode}");
            LogUnreadable(logger, kind, (int)response.StatusCode);
            return SmsReceipt.Failed(Name, failure);
        }

        if (status != Approved)
        {
            LogRefused(logger, kind, status.Value, Meaning(status.Value));
            var failure = status.Value.ToString(CultureInfo.InvariantCulture);
            return MessageAtFault(status.Value) ? SmsReceipt.Refused(Name, failure) : SmsReceipt.Failed(Name, failure);
        }

        var messageId = answer!.Entries is [{ MessageId: var id }, ..] ? id.ToString(CultureInfo.InvariantCulture) : null;
        return SmsReceipt.Accepted(Name, messageId);
    }

    /// <summary>
    /// The refusals that are the message's own fault, its number or its text: trying it again
    /// cannot help. Every other refusal is Kavenegar's or our settings' (the key, the line, the
    /// credit) and may be put right within the day the queue keeps trying (ADR 0054).
    /// </summary>
    private static bool MessageAtFault(int status) => status is 411 or 413 or 422;

    /// <summary>What the statuses most likely to happen mean, from Kavenegar's documentation, so the log says what to do.</summary>
    private static string Meaning(int status) => status switch
    {
        401 => "the account is disabled",
        403 => "the API key is wrong",
        409 => "Kavenegar cannot answer now; try later",
        411 => "the receiving number is not valid",
        412 => "the sender line is wrong (Sms:Kavenegar:Sender)",
        413 => "the text is empty or too long",
        418 => "the account's credit has run out",
        422 => "the text has characters Kavenegar does not accept",
        501 => "a trial account sends only to its owner's own number",
        _ => "see Kavenegar's status codes",
    };

    [LoggerMessage(Level = LogLevel.Error, Message = "Kavenegar refused the {Kind} SMS: status {Status}, {Meaning}")]
    private static partial void LogRefused(ILogger logger, string kind, int status, string meaning);

    [LoggerMessage(Level = LogLevel.Error, Message = "Kavenegar's answer to the {Kind} SMS could not be read (HTTP {HttpStatus})")]
    private static partial void LogUnreadable(ILogger logger, string kind, int httpStatus);

    [LoggerMessage(Level = LogLevel.Error, Message = "Kavenegar could not be reached for the {Kind} SMS: {Error}")]
    private static partial void LogUnreachable(ILogger logger, string kind, HttpRequestError error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Kavenegar did not answer the {Kind} SMS within {Seconds} seconds")]
    private static partial void LogTimedOut(ILogger logger, string kind, double seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kavenegar did not say where the messages are: status {Status}, {Meaning}; asked again later")]
    private static partial void LogStatusRefused(ILogger logger, int status, string meaning);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kavenegar could not be asked where the messages are: {Error}; asked again later")]
    private static partial void LogStatusUnreachable(ILogger logger, HttpRequestError error);

    /// <summary>The part of Kavenegar's answer read here; the rest, the text included, is ignored.</summary>
    private sealed record Answer(
        [property: JsonPropertyName("return")] AnswerReturn? Return,
        [property: JsonPropertyName("entries")] IReadOnlyList<AnswerEntry>? Entries);

    private sealed record AnswerReturn([property: JsonPropertyName("status")] int Status);

    private sealed record AnswerEntry([property: JsonPropertyName("messageid")] long MessageId);

    /// <summary>The part of <c>sms/status</c>'s answer read here.</summary>
    private sealed record StatusAnswer(
        [property: JsonPropertyName("return")] AnswerReturn? Return,
        [property: JsonPropertyName("entries")] IReadOnlyList<StatusEntry>? Entries);

    private sealed record StatusEntry(
        [property: JsonPropertyName("messageid")] long MessageId,
        [property: JsonPropertyName("status")] int Status);
}
