using Microsoft.Extensions.Logging;
using Yalfan.Domain.Notifications;

namespace Yalfan.Application.Common.Sms;

/// <summary>
/// Sends one login code the background sender took from memory, and records the send without its
/// text (ADR 0044 point 11). A provider that does not take it is logged as an error: the person
/// already had the answer a stranger gets (ADR 0044 point 10), so the log and the row are where
/// the developer finds it. Not tried again: a code lives two minutes and a second send could bring
/// two codes; the person asks again instead.
/// </summary>
public sealed partial class SendLoginCode(
    IAppDbContext db,
    ISmsSender sms,
    IClock clock,
    ILogger<SendLoginCode> logger)
{
    public async Task SendAsync(LoginCodeToSend code)
    {
        ArgumentNullException.ThrowIfNull(code);

        // Never cancelled: once the provider has the message it is sent and paid for, so its
        // record must not be lost; the provider's own timeout bounds the wait.
        var message = code.Message;
        var receipt = await sms.SendAsync(message, CancellationToken.None);
        if (!receipt.IsAccepted)
        {
            LogNotSent(logger, message.Kind, code.UserId, receipt.Provider, receipt.Failure);
        }

        var now = clock.UtcNow;
        db.SentSms.Add(receipt.IsAccepted
            ? SentSms.Accepted(message.To, message.Kind, receipt.Provider, receipt.ProviderMessageId, code.AskedAt, now)
            : SentSms.Failed(message.To, message.Kind, receipt.Provider, receipt.Failure!, code.AskedAt, now));
        await db.SaveChangesAsync(CancellationToken.None);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The {Kind} SMS for user {UserId} was not sent: {Provider} answered {Failure}")]
    private static partial void LogNotSent(ILogger logger, string kind, Guid? userId, string provider, string? failure);
}
