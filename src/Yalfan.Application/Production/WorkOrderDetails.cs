using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>
/// A work order as the panel shows it (ADR 0003): what was given, to whom, how many, at which
/// rate and by when; <see cref="IsLate"/> when pieces are still with him after that day, by the
/// workshop's today (the one rule of ADR 0042). <see cref="Rate"/> is what each accepted piece is paid, copied on the day of
/// issue; <see cref="ModelRate"/> is the model's rate for the part on that day, so another rate
/// reads as such. Amounts are in Rial. <see cref="Revision"/> goes back with every later change
/// (a delivery, a correction).
/// <para>
/// What came back (ADR 0035), counted from <see cref="Deliveries"/> over the checks not taken
/// back: <see cref="Accepted"/> good, <see cref="Rejected"/> beyond repair,
/// <see cref="Outstanding"/> still with the contractor, of which
/// <see cref="ReworkOutstanding"/> were sent back to be fixed.
/// </para>
/// <para>
/// What was taken back (ADR 0036): <see cref="TakenBack"/> pieces, moved to other work orders or
/// taken back when it was cancelled (<see cref="IsCancelled"/>). A work order issued by a move
/// names the one its pieces came from (<see cref="MovedFrom"/>); a move's row names the one they
/// went to.
/// </para>
/// <para>
/// A settled work order names its settlement (<see cref="Settlement"/>, ADR 0040) and takes no
/// change any more; null while it is open.
/// </para>
/// </summary>
public sealed record WorkOrderDetails(
    Guid Id,
    int Number,
    int Revision,
    WorkOrderProductionOrder ProductionOrder,
    OrderModel Product,
    PartSummary Part,
    WorkOrderContractor Contractor,
    int Quantity,
    long Rate,
    long ModelRate,
    DateTimeOffset IssuedAt,
    DateOnly DueOn,
    bool IsLate,
    int Accepted,
    int Rejected,
    int Outstanding,
    int ReworkOutstanding,
    int TakenBack,
    bool IsCancelled,
    WorkOrderSettlement? Settlement,
    WorkOrderLink? MovedFrom,
    IReadOnlyList<WorkOrderDeliveryDetails> Deliveries);

/// <summary>
/// One row of a work order, in the order they were written, of its <see cref="Kind"/> (ADR 0035,
/// ADR 0036). A check taken back names the reversal that took it back (<see cref="ReversedBy"/>);
/// a reversal names the check it takes back (<see cref="Reverses"/>) and why (<see cref="Reason"/>),
/// and repeats that check's counts. Both stay, so a correction is visible. A move and a
/// cancellation count the pieces taken back (<see cref="TakenBack"/>); a move names the work
/// order they went to (<see cref="MovedTo"/>), a cancellation says why.
/// </summary>
public sealed record WorkOrderDeliveryDetails(
    Guid Id,
    int Number,
    DeliveryKind Kind,
    int Accepted,
    int Rework,
    int Rejected,
    int TakenBack,
    DateTimeOffset RecordedAt,
    int? Reverses,
    int? ReversedBy,
    WorkOrderLink? MovedTo,
    string? Reason);

/// <summary>Another work order a move links to: its number and its contractor, as the panel names it.</summary>
public sealed record WorkOrderLink(Guid Id, int Number, WorkOrderContractor Contractor);

/// <summary>The settlement that closed a work order (ADR 0040): its number, as «تسویه‌ی ۳».</summary>
public sealed record WorkOrderSettlement(Guid Id, int Number);

/// <summary>
/// The production order a work order was issued from. A closed one gives nothing more out, so it
/// refuses a move of the work order (ADR 0036 question 4): the page says so before the move is typed.
/// </summary>
public sealed record WorkOrderProductionOrder(Guid Id, int Number, bool IsClosed);

/// <summary>A contractor as a work order names him, with his active flag (ADR 0022).</summary>
public sealed record WorkOrderContractor(Guid Id, string FullName, bool IsActive);

/// <summary>
/// Reads what issuing a work order needs, loads one to record what came back, and answers a work
/// order as the panel shows it.
/// </summary>
internal static class WorkOrderRecords
{
    /// <summary>The work order with its deliveries, tracked, to be changed and saved; null when there is none.</summary>
    public static Task<WorkOrder?> LoadAsync(IAppDbContext db, Guid id, CancellationToken cancellationToken) =>
        db.WorkOrders
            .Include(workOrder => workOrder.Deliveries)
            .SingleOrDefaultAsync(workOrder => workOrder.Id == id, cancellationToken);

    /// <summary>
    /// Saves what came back or was taken back, with what it is worth in the account (task 2.5).
    /// Another save of the same work order since it was loaded at <paramref name="loadedRevision"/>
    /// moved its revision in the database, so this one changes nothing and says so (ADR 0035). A
    /// move also raises the order's revision (ADR 0036): when it is the order's row that moved
    /// meanwhile, an issue or another move from the order, the answer says so instead.
    /// <para>
    /// The loser of two corrections at the same moment may instead meet the ledger's unique index
    /// first (ADR 0037 point 7): EF chooses the order of the commands, and both reverse the same
    /// entry. That failure is answered as the work order's «changed meanwhile» when its revision
    /// did move, which is the real cause (ADR 0038); any other failure is a bug and is thrown.
    /// Asking the revision keeps the database provider's error codes out of this layer.
    /// </para>
    /// </summary>
    public static async Task<Result> SaveAsync(IAppDbContext db, Guid workOrderId, int loadedRevision, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException exception)
        {
            return exception.Entries.Any(entry => entry.Entity is ProductionOrder)
                ? ProductionErrors.OrderChanged
                : ProductionErrors.WorkOrderChanged;
        }
        catch (DbUpdateException)
        {
            // The failed save was rolled back; the other one, which this save waited on, is committed.
            var revision = await db.WorkOrders.AsNoTracking()
                .Where(workOrder => workOrder.Id == workOrderId)
                .Select(workOrder => workOrder.Revision)
                .SingleAsync(cancellationToken);
            if (revision != loadedRevision)
            {
                return ProductionErrors.WorkOrderChanged;
            }

            throw;
        }
    }

    /// <summary>A contractor's name, active flag and the stages he does; null when there is none.</summary>
    public static Task<IssuingContractor?> ContractorAsync(IAppDbContext db, Guid contractorId, CancellationToken cancellationToken) =>
        db.Contractors.AsNoTracking()
            .Where(contractor => contractor.Id == contractorId)
            .Select(contractor => new IssuingContractor(
                new WorkOrderContractor(contractor.Id, contractor.FullName, contractor.IsActive),
                contractor.Stages.Select(stage => stage.StageId).ToList()))
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>
    /// The contractor a new work order is given to, as issuing and moving work check him (ADR
    /// 0003 point 8): he exists, is active and has ticked the part's kind of work. Another
    /// module's row, so the use case checks him, not the Domain.
    /// </summary>
    public static async Task<Result<IssuingContractor>> CheckContractorAsync(
        IAppDbContext db, Guid contractorId, ProductPart part, CancellationToken cancellationToken)
    {
        var contractor = await ContractorAsync(db, contractorId, cancellationToken);
        if (contractor is null)
        {
            return ProductionErrors.ContractorNotFound;
        }

        if (!contractor.Contractor.IsActive)
        {
            return ProductionErrors.ContractorInactive;
        }

        // Only an outside part has a kind of work; an inside one is refused by the Domain.
        if (part.StageId is { } stageId && !contractor.StageIds.Contains(stageId))
        {
            return ProductionErrors.ContractorStageMissing;
        }

        return contractor;
    }

    /// <summary>
    /// Every work order of the production order for the part, with its deliveries: what has been
    /// given out of it so far, less what was taken back (ADR 0036).
    /// </summary>
    public static Task<List<WorkOrder>> IssuedAsync(IAppDbContext db, Guid productionOrderId, Guid partId, CancellationToken cancellationToken) =>
        db.WorkOrders.AsNoTracking()
            .Include(workOrder => workOrder.Deliveries)
            .Where(workOrder => workOrder.ProductionOrderId == productionOrderId && workOrder.PartId == partId)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The part's rate in force on <paramref name="day"/>, or null when it has none (ADR 0021):
    /// the entries are a few per part, so the rule runs in the Domain, not in SQL.
    /// </summary>
    public static async Task<PieceRate?> ModelRateAsync(IAppDbContext db, Guid partId, DateOnly day, CancellationToken cancellationToken)
    {
        var entries = await db.PieceRates.AsNoTracking()
            .Where(rate => rate.PartId == partId && rate.StartsOn <= day)
            .ToListAsync(cancellationToken);

        return RateCard.InForceOn(entries, partId, day);
    }

    /// <summary>The work order as the panel shows it on <paramref name="today"/>, the workshop's day.</summary>
    public static async Task<WorkOrderDetails> DetailsAsync(IAppDbContext db, WorkOrder workOrder, DateOnly today, CancellationToken cancellationToken)
    {
        var order = await db.ProductionOrders.AsNoTracking()
            .Where(o => o.Id == workOrder.ProductionOrderId)
            .Select(o => new { o.Id, o.Number, o.ProductId, o.Status })
            .SingleAsync(cancellationToken);

        var product = await db.Products.AsNoTracking().SingleAsync(p => p.Id == order.ProductId, cancellationToken);

        // Parts and contractors are never deleted, so both are always found.
        var part = (await ModelParts.InOrderAsync(db, order.ProductId, cancellationToken)).Single(p => p.Id == workOrder.PartId);
        var contractor = await ContractorAsync(db, workOrder.ContractorId, cancellationToken);

        var rows = workOrder.Deliveries;
        var numbers = rows.ToDictionary(row => row.Id, row => row.Number);
        var reversedBy = rows.Where(row => row.IsReversal).ToDictionary(row => row.ReversesId!.Value, row => row.Number);

        // The work orders its moves gave pieces to, and the one whose move issued it, if any.
        var linked = rows.Where(row => row.MovedToWorkOrderId is not null).Select(row => row.MovedToWorkOrderId!.Value).ToList();
        var movedFromId = await db.WorkOrders.AsNoTracking()
            .SelectMany(other => other.Deliveries)
            .Where(row => row.MovedToWorkOrderId == workOrder.Id)
            .Select(row => (Guid?)row.WorkOrderId)
            .SingleOrDefaultAsync(cancellationToken);
        if (movedFromId is { } fromId)
        {
            linked.Add(fromId);
        }

        var links = await LinksAsync(db, linked, cancellationToken);

        // A settlement is never deleted, so a settled work order's is always found.
        var settlement = workOrder.SettlementId is { } settlementId
            ? await db.Settlements.AsNoTracking()
                .Where(s => s.Id == settlementId)
                .Select(s => new WorkOrderSettlement(s.Id, s.Number))
                .SingleAsync(cancellationToken)
            : null;

        var deliveries = rows
            .Select(row => new WorkOrderDeliveryDetails(
                row.Id,
                row.Number,
                row.Kind,
                row.Accepted,
                row.Rework,
                row.Rejected,
                row.TakenBack,
                row.RecordedAt,
                row.ReversesId is { } reverses ? numbers[reverses] : null,
                reversedBy.TryGetValue(row.Id, out var reversal) ? reversal : null,
                row.MovedToWorkOrderId is { } movedTo ? links[movedTo] : null,
                row.Reason))
            .ToList();

        return new WorkOrderDetails(
            workOrder.Id,
            workOrder.Number,
            workOrder.Revision,
            new WorkOrderProductionOrder(order.Id, order.Number, order.Status == ProductionOrderStatus.Closed),
            new OrderModel(product.Id, product.Number, product.PersianName, product.IsActive),
            part,
            contractor!.Contractor,
            workOrder.Quantity,
            workOrder.Rate.Amount,
            workOrder.ModelRate.Amount,
            workOrder.IssuedAt,
            workOrder.DueOn,
            workOrder.IsLateOn(today),
            workOrder.Accepted,
            workOrder.Rejected,
            workOrder.Outstanding,
            workOrder.ReworkOutstanding,
            workOrder.TakenBack,
            workOrder.IsCancelled,
            settlement,
            movedFromId is { } from ? links[from] : null,
            deliveries);
    }

    /// <summary>Other work orders a move links to, by id: their numbers and contractors.</summary>
    private static async Task<Dictionary<Guid, WorkOrderLink>> LinksAsync(IAppDbContext db, List<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var workOrders = await db.WorkOrders.AsNoTracking()
            .Where(workOrder => ids.Contains(workOrder.Id))
            .Select(workOrder => new { workOrder.Id, workOrder.Number, workOrder.ContractorId })
            .ToListAsync(cancellationToken);
        var contractorIds = workOrders.Select(workOrder => workOrder.ContractorId).Distinct().ToList();
        var contractors = await db.Contractors.AsNoTracking()
            .Where(contractor => contractorIds.Contains(contractor.Id))
            .Select(contractor => new WorkOrderContractor(contractor.Id, contractor.FullName, contractor.IsActive))
            .ToDictionaryAsync(contractor => contractor.Id, cancellationToken);

        return workOrders.ToDictionary(
            workOrder => workOrder.Id,
            workOrder => new WorkOrderLink(workOrder.Id, workOrder.Number, contractors[workOrder.ContractorId]));
    }
}

/// <summary>A contractor as issuing reads him: his name and flag, and the stages he does.</summary>
internal sealed record IssuingContractor(WorkOrderContractor Contractor, IReadOnlyList<Guid> StageIds);
