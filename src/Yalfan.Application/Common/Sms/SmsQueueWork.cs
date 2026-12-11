using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Yalfan.Domain.Notifications;

namespace Yalfan.Application.Common.Sms;

/// <summary>
/// One round of the SMS queue's background worker (ADR 0054): sends the queued messages that are
/// due, and asks the provider where the messages it took are. The worker in Infrastructure runs a
/// round every few seconds, one at a time.
/// </summary>
public sealed partial class SmsQueueWork(
    IAppDbContext db,
    ISmsSender sms,
    IClock clock,
    ILogger<SmsQueueWork> logger)
{
    /// <summary>Messages sent in one round; the rest wait for the next, a few seconds later.</summary>
    public const int SendBatch = 50;

    /// <summary>Messages asked about in one call: Kavenegar takes at most 500 ids at a time.</summary>
    public const int CheckBatch = 500;

    /// <summary>The reason recorded for a message that could not be handed to the provider at all.</summary>
    public const string CannotSend = "error";

    /// <summary>
    /// Sends the due messages, oldest first. Each is saved right after its own send, so if the API
    /// stops in between, at most one is sent again, and its local id keeps the provider from
    /// sending it twice. A failure worth trying again ends the round's sending: it is the
    /// provider's or our settings' (unreachable, out of credit), so the next message would only
    /// wait out the same timeout; the rest go in the next rounds. A message that cannot be sent at
    /// all (its values cannot be worded: a bug) is given up at once, so it never holds the ones
    /// behind it (found by the review of 10.1).
    /// </summary>
    public async Task SendDueAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var due = await db.SentSms
            .Where(row => row.Outcome == SentSmsOutcome.Queued && row.NextAttemptAt <= now)
            .OrderBy(row => row.NextAttemptAt)
            .ThenBy(row => row.QueuedAt)
            .Take(SendBatch)
            .ToListAsync(cancellationToken);

        foreach (var row in due)
        {
            var providerFailing = false;
            if (row.GiveUpIfTooOld(clock.UtcNow))
            {
                LogGivenUp(logger, row.Id, row.Kind, row.Failure);
            }
            else
            {
                // Not cancelled when the API stops: once the provider has the message it is sent,
                // and its record must say so. The provider's own timeout bounds the wait.
                SmsReceipt receipt;
                try
                {
                    receipt = await sms.SendAsync(new SmsMessage(row.MobileNumber, row.Kind, row.Values!, row.LocalId), CancellationToken.None);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // The adapters answer every provider failure in the receipt; only a bug throws,
                    // such as values its words cannot read. Trying it again would throw again.
                    LogCannotSend(logger, exception, row.Id, row.Kind);
                    receipt = SmsReceipt.Refused(sms.Name, CannotSend);
                }

                Record(row, receipt);
                providerFailing = receipt.Retryable;
            }

            await db.SaveChangesAsync(CancellationToken.None);
            if (providerFailing)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Asks the provider about the messages it took that are still on their way and were not
    /// asked about in the last five minutes; one past the 48 hours the provider keeps a status is
    /// recorded as unknown. Only the current provider's messages are asked about: another's ids
    /// mean nothing to it.
    /// </summary>
    public async Task CheckDeliveriesAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var knownSince = now - SentSms.DeliveryKnownFor;
        var askedBefore = now - SentSms.DeliveryCheckEvery;

        var tooOld = await OnItsWay()
            .Where(row => row.SentAt <= knownSince)
            .ToListAsync(cancellationToken);
        tooOld.ForEach(row => row.GiveUpDeliveryIfTooOld(now));

        var toAsk = await OnItsWay()
            .Where(row => row.Provider == sms.Name
                && row.ProviderMessageId != null
                && row.SentAt > knownSince
                && (row.DeliveryCheckedAt ?? row.SentAt) <= askedBefore)
            .OrderBy(row => row.SentAt)
            .Take(CheckBatch)
            .ToListAsync(cancellationToken);

        if (toAsk.Count > 0)
        {
            // An id the provider repeats in its answer keeps its last report, never an error that
            // would stop the asking (found by the review of 10.1).
            var reports = new Dictionary<string, SmsDeliveryReport>(StringComparer.Ordinal);
            foreach (var report in await sms.CheckAsync([.. toAsk.Select(row => row.ProviderMessageId!)], cancellationToken))
            {
                reports[report.ProviderMessageId] = report;
            }

            var checkedAt = clock.UtcNow;
            foreach (var row in toAsk)
            {
                // Without an answer it is still marked as asked, so a provider that cannot be
                // reached is asked again in five minutes, not in every round.
                if (reports.TryGetValue(row.ProviderMessageId!, out var report))
                {
                    row.RecordDelivery(report.Delivery, report.Code, checkedAt);
                }
                else
                {
                    row.RecordAskedWithoutAnswer(checkedAt);
                }
            }
        }

        await db.SaveChangesAsync(CancellationToken.None);
    }

    private IQueryable<SentSms> OnItsWay() => db.SentSms.Where(row =>
        row.Outcome == SentSmsOutcome.Accepted && (row.Delivery == null || row.Delivery == SmsDelivery.Pending));

    private void Record(SentSms row, SmsReceipt receipt)
    {
        var now = clock.UtcNow;
        if (receipt.IsAccepted)
        {
            row.RecordAccepted(receipt.Provider, receipt.ProviderMessageId, now);
            return;
        }

        row.RecordFailure(receipt.Provider, receipt.Failure!, final: !receipt.Retryable, now);
        if (row.Outcome == SentSmsOutcome.Failed)
        {
            LogGivenUp(logger, row.Id, row.Kind, row.Failure);
        }
        else
        {
            LogRetry(logger, row.Id, row.Kind, receipt.Provider, receipt.Failure, row.NextAttemptAt!.Value);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMS {SmsId} ({Kind}) not sent: {Provider} answered {Failure}; tried again at {NextAttemptAt:O}")]
    private static partial void LogRetry(ILogger logger, Guid smsId, string kind, string provider, string? failure, DateTimeOffset nextAttemptAt);

    [LoggerMessage(Level = LogLevel.Error, Message = "SMS {SmsId} ({Kind}) could not be handed to the provider; given up")]
    private static partial void LogCannotSend(ILogger logger, Exception exception, Guid smsId, string kind);

    [LoggerMessage(Level = LogLevel.Error, Message = "SMS {SmsId} ({Kind}) given up, never sent: {Failure}")]
    private static partial void LogGivenUp(ILogger logger, Guid smsId, string kind, string? failure);
}
