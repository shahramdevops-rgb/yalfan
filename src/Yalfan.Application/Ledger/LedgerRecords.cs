using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Ledger;

/// <summary>
/// Answers an account as the panel reads it, keeps its revision for the entries typed in it, and
/// takes a work entry back for the corrections of its delivery.
/// </summary>
internal static class LedgerRecords
{
    /// <summary>
    /// The contractor's account (ADR 0037, ADR 0039): every entry in the order saved, the balance
    /// added up from them, the revision of the entries typed in it, the pieces he still has out
    /// for rework, his work orders not settled yet and his settlements (ADR 0040); null when there
    /// is no such contractor.
    /// </summary>
    public static async Task<ContractorAccount?> AccountAsync(IAppDbContext db, Guid contractorId, CancellationToken cancellationToken)
    {
        var contractor = await db.Contractors.AsNoTracking()
            .Where(c => c.Id == contractorId)
            .Select(c => new { c.Id, c.FullName, c.IsActive, c.Iban })
            .SingleOrDefaultAsync(cancellationToken);
        if (contractor is null)
        {
            return null;
        }

        // Entries saved in one save share their moment; the id keeps their order the same on every read.
        var entries = await db.LedgerEntries.AsNoTracking()
            .Where(entry => entry.ContractorId == contractorId)
            .OrderBy(entry => entry.RecordedAt)
            .ThenBy(entry => entry.Id)
            .ToListAsync(cancellationToken);

        var payLines = await PayLinesAsync(db, entries, cancellationToken);
        var transfers = await TransfersAsync(db, entries, cancellationToken);
        var credited = await CreditedAsync(db, entries, cancellationToken);
        var unsettled = await UnsettledAsync(db, contractorId, cancellationToken);

        return new ContractorAccount(
            new AccountContractor(contractor.Id, contractor.FullName, contractor.IsActive, contractor.Iban?.Masked),
            LedgerEntry.Balance(entries).Amount,
            Revision(entries),
            unsettled.Sum(workOrder => workOrder.ReworkOutstanding),
            Details(entries, payLines, transfers, credited),
            UnsettledList(unsettled),
            await SettlementsAsync(db, contractorId, entries, payLines, cancellationToken));
    }

    /// <summary>
    /// The account's revision as the database holds it now: the number of its last typed entry,
    /// 0 before the first (ADR 0039).
    /// </summary>
    public static async Task<int> RevisionAsync(IAppDbContext db, Guid contractorId, CancellationToken cancellationToken) =>
        await db.LedgerEntries.AsNoTracking()
            .Where(entry => entry.ContractorId == contractorId)
            .MaxAsync(entry => entry.TypedNumber, cancellationToken) ?? 0;

    /// <summary>
    /// Saves an entry typed in the account from a page that saw <paramref name="loadedRevision"/>,
    /// which took the next number. When another save took that number at the same moment, the
    /// unique index refuses this one and the account's revision has moved, so it is answered as
    /// changed meanwhile; any other failure is a bug and is thrown. Asking the revision keeps the
    /// database provider's error codes out of this layer (as ADR 0038 point 9).
    /// </summary>
    public static async Task<Result> SaveTypedAsync(
        IAppDbContext db, Guid contractorId, int loadedRevision, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException)
        {
            // The failed save was rolled back; the other one, which this save waited on, is committed.
            if (await RevisionAsync(db, contractorId, cancellationToken) != loadedRevision)
            {
                return LedgerErrors.AccountChanged;
            }

            throw;
        }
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
    /// Takes back a work entry for its delivery's correction (ADR 0038): the reversal names the
    /// correction's reversal row and is added to be saved in the caller's own save, with the
    /// rows. An entry taken back already is refused here; for two saves at the same moment the
    /// database's unique index refuses the second.
    /// </summary>
    public static async Task<Result<LedgerEntry>> ReverseWorkAsync(
        IAppDbContext db,
        Guid contractorId,
        Guid entryId,
        string? reason,
        Guid reversalRowId,
        DateTimeOffset recordedAt,
        CancellationToken cancellationToken)
    {
        var entry = await db.LedgerEntries.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == entryId && e.ContractorId == contractorId, cancellationToken);
        if (entry is null)
        {
            return LedgerErrors.EntryNotFound;
        }

        if (await IsReversedAsync(db, entryId, cancellationToken))
        {
            return LedgerErrors.EntryReversed;
        }

        var reversal = entry.ReverseWork(reason, reversalRowId, recordedAt);
        if (reversal.IsSuccess)
        {
            db.LedgerEntries.Add(reversal.Value);
        }

        return reversal;
    }

    /// <summary>Whether a reversal of the entry is saved already: another row's fact, so the Domain cannot see it.</summary>
    public static Task<bool> IsReversedAsync(IAppDbContext db, Guid entryId, CancellationToken cancellationToken) =>
        db.LedgerEntries.AnyAsync(e => e.ReversesId == entryId, cancellationToken);

    /// <summary>The last number of the typed entries among <paramref name="entries"/>, all of one account.</summary>
    private static int Revision(IReadOnlyList<LedgerEntry> entries) =>
        entries.Max(entry => entry.TypedNumber) ?? 0;

    /// <summary>
    /// The entries, in the order given, each naming the reversal that took it back or the entry it
    /// takes back, a work entry what it pays, an advance or a payment its transfer, and a credit
    /// its work order.
    /// </summary>
    private static List<LedgerEntryDetails> Details(
        IReadOnlyList<LedgerEntry> entries,
        IReadOnlyDictionary<Guid, PayLine> payLines,
        IReadOnlyDictionary<Guid, TransferDetails> transfers,
        IReadOnlyDictionary<Guid, EntryWorkOrder> credited)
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
                entry.WorkOrderDeliveryId is { } row ? payLines[row] : null,
                entry.BankTransferId is { } transfer ? transfers[transfer] : null,
                entry.WorkOrderId is { } workOrder ? credited[workOrder] : null))
            .ToList();
    }

    /// <summary>
    /// The work order each credit makes right (ADR 0041), by its number. Production's rows, read
    /// through the shared database (ARCHITECTURE.md 5); a work order is never deleted, so each is found.
    /// </summary>
    private static async Task<IReadOnlyDictionary<Guid, EntryWorkOrder>> CreditedAsync(
        IAppDbContext db, IReadOnlyList<LedgerEntry> entries, CancellationToken cancellationToken)
    {
        var ids = entries
            .Where(entry => entry.WorkOrderId is not null)
            .Select(entry => entry.WorkOrderId!.Value)
            .Distinct()
            .ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, EntryWorkOrder>();
        }

        return await db.WorkOrders.AsNoTracking()
            .Where(workOrder => ids.Contains(workOrder.Id))
            .Select(workOrder => new EntryWorkOrder(workOrder.Id, workOrder.Number))
            .ToDictionaryAsync(workOrder => workOrder.Id, cancellationToken);
    }

    /// <summary>The transfer each advance and payment records (ADR 0039), its IBAN masked as on every screen.</summary>
    private static async Task<IReadOnlyDictionary<Guid, TransferDetails>> TransfersAsync(
        IAppDbContext db, IReadOnlyList<LedgerEntry> entries, CancellationToken cancellationToken)
    {
        var ids = entries
            .Where(entry => entry.BankTransferId is not null)
            .Select(entry => entry.BankTransferId!.Value)
            .ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, TransferDetails>();
        }

        var transfers = await db.BankTransfers.AsNoTracking()
            .Where(transfer => ids.Contains(transfer.Id))
            .ToListAsync(cancellationToken);

        return transfers.ToDictionary(
            transfer => transfer.Id,
            transfer => new TransferDetails(transfer.PaidOn, transfer.Iban.Masked, transfer.BankReference));
    }

    /// <summary>
    /// His work orders not settled yet (ADR 0040), with their rows, in the order of their numbers:
    /// the pieces still out for rework are counted from them for the warning when he is paid
    /// (decided 1405/09/06), and the list a settlement is ticked from. A settled work order has no
    /// piece out, so it is not read (ADR 0039 point 17 left this narrowing to 2.7). The rows are
    /// read because the walk of the rework cannot be written in SQL.
    /// </summary>
    private static Task<List<WorkOrder>> UnsettledAsync(IAppDbContext db, Guid contractorId, CancellationToken cancellationToken) =>
        db.WorkOrders.AsNoTracking()
            .Include(workOrder => workOrder.Deliveries)
            .Where(workOrder => workOrder.ContractorId == contractorId && workOrder.SettlementId == null)
            .OrderBy(workOrder => workOrder.Number)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The work orders to tick for a settlement: not cancelled, and holding something, pieces back
    /// or still with him. One whose every piece was moved before any came back holds nothing.
    /// </summary>
    private static List<UnsettledWorkOrder> UnsettledList(List<WorkOrder> workOrders) =>
        workOrders
            .Where(workOrder => !workOrder.IsCancelled && (workOrder.Accepted + workOrder.Rejected > 0 || workOrder.Outstanding > 0))
            .Select(workOrder => new UnsettledWorkOrder(
                workOrder.Id,
                workOrder.Number,
                workOrder.Revision,
                workOrder.Accepted,
                workOrder.Rejected,
                workOrder.Rate.Amount,
                (workOrder.Rate * workOrder.Accepted).Amount,
                workOrder.Outstanding,
                workOrder.ReworkOutstanding,
                workOrder.IsSettleable))
            .ToList();

    /// <summary>
    /// His settlements (ADR 0040), each with its work orders, and its work and balance added up
    /// from <paramref name="entries"/>, the whole account: the work is the pay lines of its work
    /// orders, the balance every entry recorded up to its moment. Nothing of either is stored.
    /// </summary>
    private static async Task<List<SettlementDetails>> SettlementsAsync(
        IAppDbContext db,
        Guid contractorId,
        IReadOnlyList<LedgerEntry> entries,
        IReadOnlyDictionary<Guid, PayLine> payLines,
        CancellationToken cancellationToken)
    {
        var settlements = await db.Settlements.AsNoTracking()
            .Where(settlement => settlement.ContractorId == contractorId)
            .OrderBy(settlement => settlement.Number)
            .ToListAsync(cancellationToken);
        if (settlements.Count == 0)
        {
            return [];
        }

        var settled = await db.WorkOrders.AsNoTracking()
            .Where(workOrder => workOrder.ContractorId == contractorId && workOrder.SettlementId != null)
            .OrderBy(workOrder => workOrder.Number)
            .Select(workOrder => new { workOrder.Id, workOrder.Number, workOrder.SettlementId, Rate = workOrder.Rate.Amount })
            .ToListAsync(cancellationToken);

        // What each work order's pay lines add up to, net of corrections: a reversal takes its
        // check's pieces and pay back.
        var paid = entries
            .Where(entry => entry.WorkOrderDeliveryId is not null)
            .Select(entry => (Entry: entry, Line: payLines[entry.WorkOrderDeliveryId!.Value]))
            .GroupBy(pair => pair.Line.WorkOrderId)
            .ToDictionary(
                group => group.Key,
                group => (
                    Pieces: group.Sum(pair => pair.Entry.IsReversal ? -pair.Line.Pieces : pair.Line.Pieces),
                    Work: LedgerEntry.Balance(group.Select(pair => pair.Entry)).Amount));

        return settlements
            .Select(settlement =>
            {
                var workOrders = settled
                    .Where(workOrder => workOrder.SettlementId == settlement.Id)
                    .Select(workOrder =>
                    {
                        var (pieces, work) = paid.GetValueOrDefault(workOrder.Id);
                        return new SettledWorkOrder(workOrder.Id, workOrder.Number, pieces, workOrder.Rate, work);
                    })
                    .ToList();

                return new SettlementDetails(
                    settlement.Id,
                    settlement.Number,
                    settlement.RecordedAt,
                    workOrders.Sum(workOrder => workOrder.Work),
                    LedgerEntry.Balance(entries.Where(entry => entry.RecordedAt <= settlement.RecordedAt)).Amount,
                    workOrders);
            })
            .ToList();
    }
}
