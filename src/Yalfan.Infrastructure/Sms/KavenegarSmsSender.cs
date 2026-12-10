using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Yalfan.Application.Common.Sms;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// Sends through Kavenegar's REST API, <c>sms/send</c>, from the service line (ADR 0044). The API
/// key is part of every request's address (<c>v1/{key}/sms/send.json</c>), so the client factory's
/// own logging is removed where this client is registered, and nothing here logs the address,
/// the text or the answer's body, which repeats the text and so the code. Not retried: a code
/// lives two minutes and a second send could bring two codes; the person asks again instead.
/// </summary>
internal sealed partial class KavenegarSmsSender(
    HttpClient http,
    IOptionsMonitor<SmsOptions> options,
    ILogger<KavenegarSmsSender> logger) : ISmsSender
{
    public const string Name = SmsProviders.Kavenegar;

    public static readonly Uri BaseAddress = new("https://api.kavenegar.com/");

    /// <summary>Long enough for a slow answer; short enough that a stuck provider does not hold a login request.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Kavenegar's <c>return.status</c> when it took the message.</summary>
    private const int Approved = 200;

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

        var address = new Uri($"v1/{Uri.EscapeDataString(settings.Kavenegar.ApiKey!)}/sms/send.json", UriKind.Relative);
        using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = new FormUrlEncodedContent(fields) };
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

    private async Task<SmsReceipt> ReadAsync(HttpResponseMessage response, string kind, CancellationToken cancellationToken)
    {
        Answer? answer;
        try
        {
            answer = JsonSerializer.Deserialize<Answer>(await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // Not JSON, or a character set that cannot be read (a filter's page could send one):
            // an answer that is not Kavenegar's, never a 500 that only staff numbers could get.
            answer = null;
        }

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
            return SmsReceipt.Failed(Name, status.Value.ToString(CultureInfo.InvariantCulture));
        }

        var messageId = answer!.Entries is [{ MessageId: var id }, ..] ? id.ToString(CultureInfo.InvariantCulture) : null;
        return SmsReceipt.Accepted(Name, messageId);
    }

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

    /// <summary>The part of Kavenegar's answer read here; the rest, the text included, is ignored.</summary>
    private sealed record Answer(
        [property: JsonPropertyName("return")] AnswerReturn? Return,
        [property: JsonPropertyName("entries")] IReadOnlyList<AnswerEntry>? Entries);

    private sealed record AnswerReturn([property: JsonPropertyName("status")] int Status);

    private sealed record AnswerEntry([property: JsonPropertyName("messageid")] long MessageId);
}
