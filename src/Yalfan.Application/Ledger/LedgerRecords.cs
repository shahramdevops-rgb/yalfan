using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>Answers an account as the panel reads it, and takes an entry back for the use cases that correct one.</summary>
internal static class LedgerRecords
{
    /// <summary>
    /// The entries, in the order given, each naming the reversal that took it back or the entry it
    /// takes back, and a work entry what it pays, from <paramref name="payLines"/> by delivery row.
    /// </summary>
    public static IReadOnlyList<LedgerEntryDetails> Details(
        IReadOnlyList<LedgerEntry> entries, IReadOnlyDictionary<Guid, PayLine> payLines)
    {
        var reversedBy = entries
            .Where(entry => entry.ReversesId is not null)
            .ToDictionary(entry => entry.ReversesId!.Value, entry => entry.Id);

        return entries
            .Select(entry => new LedgerEntryDetails(
                entry.Id,
                entry.Kind,
                entry.Amount.Amount,
                entry.RecordedAt,
                entry.ReversesId,
                reversedBy.TryGetValue(entry.Id, out var reversal) ? reversal : null,
                entry.Reason,
                entry.WorkOrderDeliveryId is { } row ? payLines[row] : null))
            .ToList();
    }

    /// <summary>
    /// What each work entry pays, by the delivery row it names (ADR 0038). Production's rows, read
    /// through the shared database (ARCHITECTURE.md 5); a row is never deleted, so each is found.
    /// </summary>
    public static async Task<IReadOnlyDictionary<Guid, PayLine>> PayLinesAsync(
        IAppDbContext db, IReadOnlyList<LedgerEntry> entries, CancellationToken cancellationToken)
    {
        var rows = entries
            .Where(entry => entry.WorkOrderDeliveryId is not null)
            .Select(entry => entry.WorkOrderDeliveryId!.Value)
            .ToList();
        if (rows.Count == 0)
        {
            return new Dictionary<Guid, PayLine>();
        }

        var lines = await db.WorkOrders.AsNoTracking()
            .SelectMany(workOrder => workOrder.Deliveries
                .Where(delivery => rows.Contains(delivery.Id))
                .Select(delivery => new
                {
                    delivery.Id,
                    Line = new PayLine(workOrder.Id, workOrder.Number, delivery.Number, delivery.Accepted, workOrder.Rate.Amount),
                }))
            .ToListAsync(cancellationToken);

        return lines.ToDictionary(line => line.Id, line => line.Line);
    }

    /// <summary>
    /// Takes back one entry typed in a contractor's account with its reason (ADR 0037): the
    /// reversal is added to be saved by the caller, in the same save as whatever it corrects. An
    /// entry taken back already is refused here; for two saves at the same moment the database's
    /// unique index refuses the second.
    /// </summary>
    public static Task<Result<LedgerEntry>> ReverseAsync(
        IAppDbContext db,
        Guid contractorId,
        Guid entryId,
        string? reason,
        DateTimeOffset recordedAt,
        CancellationToken cancellationToken) =>
        ReverseAsync(db, contractorId, entryId, reason, recordedAt, workOrderDeliveryId: null, cancellationToken);

    /// <summary>
    /// Takes back one entry as the overload without a delivery does; a work entry's reversal names
    /// the delivery's reversal row that takes its check back (<paramref name="workOrderDeliveryId"/>,
    /// ADR 0038), posted by <see cref="PayLines"/>.
    /// </summary>
    public static async Task<Result<LedgerEntry>> ReverseAsync(
        IAppDbContext db,
        Guid contractorId,
        Guid entryId,
        string? reason,
        DateTimeOffset recordedAt,
        Guid? workOrderDeliveryId,
        CancellationToken cancellationToken)
    {
        var entry = await db.LedgerEntries.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == entryId && e.ContractorId == contractorId, cancellationToken);
        if (entry is null)
        {
            return LedgerErrors.EntryNotFound;
        }

        if (await db.LedgerEntries.AnyAsync(e => e.ReversesId == entryId, cancellationToken))
        {
            return LedgerErrors.EntryReversed;
        }

        var reversal = entry.Reverse(reason, recordedAt, workOrderDeliveryId);
        if (reversal.IsSuccess)
        {
            db.LedgerEntries.Add(reversal.Value);
        }

        return reversal;
    }
}
