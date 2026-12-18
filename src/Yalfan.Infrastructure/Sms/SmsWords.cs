using Microsoft.Extensions.Options;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// Words a message again for the owner's list (ADR 0055) with <see cref="SmsTexts"/>, on the
/// hosts the providers write: the configured ones, or <c>localhost</c> where none is set, as the
/// log provider writes them in Development; none while <c>Sms:Links</c> is off. The words are those
/// a message would have now, so one sent before the switch was turned reads as the switch is.
/// </summary>
internal sealed class SmsWords(IOptionsMonitor<SmsOptions> options) : ISmsWords
{
    public string? Of(MobileNumber to, string kind, IReadOnlyDictionary<string, string> values)
    {
        try
        {
            return SmsTexts.For(new SmsMessage(to, kind, values), SmsHosts.From(options.CurrentValue, "localhost"));
        }
        catch (Exception exception) when (exception is KeyNotFoundException or FormatException or OverflowException or ArgumentException)
        {
            // Values its words cannot read: the queue gave such a message up as "error" (ADR 0054
            // point 4), and the list shows it without words rather than failing the whole page.
            return null;
        }
    }
}
