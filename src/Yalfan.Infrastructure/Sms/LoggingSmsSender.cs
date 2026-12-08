using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// Development stand-in for an SMS provider: the message, worded as a real provider would send
/// it, login code included, goes to the log (console and Seq) instead of a phone, and the last
/// one per number and kind is kept, so the panel can show the login code on its page in
/// Development (ADR 0012). <see cref="SmsOptionsValidator"/> keeps it out of production.
/// </summary>
internal sealed partial class LoggingSmsSender(
    ILogger<LoggingSmsSender> logger,
    IClock clock,
    IOptions<SmsOptions> options) : ISmsSender, ISmsOutbox
{
    public const string Name = SmsProviders.Log;

    private readonly ConcurrentDictionary<(string Mobile, string Kind), KeptSms> _kept = new();

    public Task<SmsReceipt> SendAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        var text = SmsTexts.For(message, options.Value.PanelHost ?? "localhost");
        LogMessage(logger, message.To.Value, message.Kind, text);
        _kept[(message.To.Value, message.Kind)] = new KeptSms(message, clock.UtcNow);
        return Task.FromResult(SmsReceipt.Accepted(Name, null));
    }

    public KeptSms? Last(MobileNumber to, string kind) =>
        _kept.TryGetValue((to.Value, kind), out var kept) ? kept : null;

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "SMS not sent (development log provider) to {Mobile}, {Kind}:\n{Text}")]
    private static partial void LogMessage(ILogger logger, string mobile, string kind, string text);
}

/// <summary>The outbox with a real provider: it keeps nothing, so the Development login page shows nothing (ADR 0044).</summary>
internal sealed class EmptySmsOutbox : ISmsOutbox
{
    public static readonly EmptySmsOutbox Instance = new();

    public KeptSms? Last(MobileNumber to, string kind) => null;
}
