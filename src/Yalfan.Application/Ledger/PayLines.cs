using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Ledger;

/// <summary>
/// Pay lines (task 2.5, ADR 0038): what a work order's delivery rows are worth, posted to its
/// contractor's account in the same save as the rows, so the account never lags behind the checks.
/// The Ledger module's own way in for Production's use cases, which change the account only
/// through it (ARCHITECTURE.md 5). One entry per row: a check of good pieces credits them × the
/// work order's copied rate; the reversal of such a check takes that entry back with the
/// correction's reason. A check of no good piece, its reversal and pieces taken back post nothing.
/// </summary>
internal static class PayLines
{
    /// <summary>Posts a check's good pieces × its work order's rate; a check of no good piece posts nothing.</summary>
    public static void PostCheck(IAppDbContext db, WorkOrder workOrder, WorkOrderDelivery check)
    {
        if (check.Kind != DeliveryKind.Check)
        {
            throw new ArgumentException("Only a check is paid; a reversal takes its check's pay back.", nameof(check));
        }

        var pay = workOrder.PayFor(check);
        if (pay.IsZero)
        {
            return;
        }

        db.LedgerEntries.Add(LedgerEntry.ForWork(workOrder.ContractorId, check.Id, pay, check.RecordedAt));
    }

    /// <summary>
    /// Posts a correction (ADR 0035 point 7): the wrong check's entry, when it had one, taken back
    /// with the correction's reason, naming the reversal row; then the right counts' check, when
    /// any. Answers <see cref="LedgerErrors.EntryReversed"/> when another save took the entry back
    /// since the work order was loaded.
    /// </summary>
    public static async Task<Result> PostCorrectionAsync(
        IAppDbContext db, WorkOrder workOrder, DeliveryCorrection correction, CancellationToken cancellationToken)
    {
        var reversal = correction.Reversal;
        if (!workOrder.PayFor(reversal).IsZero)
        {
            // Every check of good pieces has its entry: posted with it, or by the migration for the
            // checks saved before pay lines existed (ADR 0038). None is a bug.
            var entryId = await db.LedgerEntries.AsNoTracking()
                .Where(entry => entry.WorkOrderDeliveryId == reversal.ReversesId)
                .Select(entry => (Guid?)entry.Id)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException($"The check {reversal.ReversesId} has good pieces but no pay line.");

            var reversed = await LedgerRecords.ReverseWorkAsync(
                db, workOrder.ContractorId, entryId, reversal.Reason, reversal.Id, reversal.RecordedAt, cancellationToken);
            if (reversed.IsFailure)
            {
                return reversed.Error;
            }
        }

        if (correction.Check is { } check)
        {
            PostCheck(db, workOrder, check);
        }

        return Result.Success();
    }
}
