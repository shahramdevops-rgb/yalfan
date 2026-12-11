using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Domain.Notifications;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// Development stand-in for an SMS provider: the message, worded as a real provider would send
/// it, login code included, goes to the log (console and Seq) instead of a phone, and the last
/// one per number and kind is kept, so the panel can show the login code on its page in
/// Development (ADR 0012). <see cref="SmsOptionsValidator"/> keeps it out of production, except on
/// the server until <see cref="SmsOptions.LogUntil"/>; from that instant it writes no code and
/// fails every send, so the door closes even while the API keeps running (ADR 0044 point 16).
/// Each message gets an id of its own and is reported delivered when asked, so Development shows
/// the queue's whole path (ADR 0054).
/// </summary>
internal sealed partial class LoggingSmsSender(
    ILogger<LoggingSmsSender> logger,
    IClock clock,
    IOptionsMonitor<SmsOptions> options) : ISmsSender, ISmsOutbox
{
    /// <summary>The status code it reports: not Kavenegar's, so a delivery it reports is never mistaken for a real one.</summary>
    public const string DeliveredCode = "log";

    private readonly ConcurrentDictionary<(string Mobile, string Kind), KeptSms> _kept = new();

    public string Name => SmsProviders.Log;

    public Task<SmsReceipt> SendAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        var settings = options.CurrentValue;
        if (settings.LogUntil is { } until && clock.UtcNow >= until)
        {
            LogClosed(logger, message.Kind, until);
            return Task.FromResult(SmsReceipt.Failed(Name, "closed"));
        }

        var text = SmsTexts.For(message, SmsHosts.From(settings, "localhost"));
        LogMessage(logger, Masked(message.To), message.Kind, text);
        _kept[(message.To.Value, message.Kind)] = new KeptSms(message, clock.UtcNow);
        return Task.FromResult(SmsReceipt.Accepted(Name, Guid.NewGuid().ToString("N")));
    }

    public Task<IReadOnlyList<SmsDeliveryReport>> CheckAsync(IReadOnlyCollection<string> providerMessageIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(providerMessageIds);
        return Task.FromResult<IReadOnlyList<SmsDeliveryReport>>(
            [.. providerMessageIds.Select(id => new SmsDeliveryReport(id, SmsDelivery.Delivered, DeliveredCode))]);
    }

    public KeptSms? Last(MobileNumber to, string kind) =>
        _kept.TryGetValue((to.Value, kind), out var kept) ? kept : null;

    // The last four digits tell the people logging in apart; the whole number is personal data,
    // which stays out of the log (ADR 0011), on the server too.
    private static string Masked(MobileNumber mobile) =>
        string.Concat("*******", mobile.Value.AsSpan(mobile.Value.Length - 4));

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "SMS not sent (log provider) to {Mobile}, {Kind}:\n{Text}")]
    private static partial void LogMessage(ILogger logger, string mobile, string kind, string text);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "SMS {Kind} not written: the log provider closed at {Until:O} (Sms:LogUntil). Set Sms:Provider to Kavenegar with its key (ADR 0044).")]
    private static partial void LogClosed(ILogger logger, string kind, DateTimeOffset until);
}

/// <summary>The outbox with a real provider: it keeps nothing, so the Development login page shows nothing (ADR 0044).</summary>
internal sealed class EmptySmsOutbox : ISmsOutbox
{
    public static readonly EmptySmsOutbox Instance = new();

    public KeptSms? Last(MobileNumber to, string kind) => null;
}
