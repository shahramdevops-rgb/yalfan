using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>
/// A work order as the panel shows it (ADR 0003): what was given, to whom, how many, at which
/// rate and by when. <see cref="Rate"/> is what each accepted piece is paid, copied on the day of
/// issue; <see cref="ModelRate"/> is the model's rate for the part on that day, so another rate
/// reads as such. Amounts are in Rial. <see cref="Revision"/> goes back with every later change
/// (a delivery, a correction).
/// <para>
/// What came back (ADR 0035), counted from <see cref="Deliveries"/> over the checks not taken
/// back: <see cref="Accepted"/> good, <see cref="Rejected"/> beyond repair,
/// <see cref="Outstanding"/> still with the contractor, of which
/// <see cref="ReworkOutstanding"/> were sent back to be fixed.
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
    int Accepted,
    int Rejected,
    int Outstanding,
    int ReworkOutstanding,
    IReadOnlyList<WorkOrderDeliveryDetails> Deliveries);

/// <summary>
/// One check or reversal of a work order, in the order they were written (ADR 0035). A check
/// taken back names the reversal that took it back (<see cref="ReversedBy"/>); a reversal names
/// the check it takes back (<see cref="Reverses"/>) and why (<see cref="Reason"/>), and repeats
/// that check's counts. Both stay, so a correction is visible.
/// </summary>
public sealed record WorkOrderDeliveryDetails(
    Guid Id,
    int Number,
    int Accepted,
    int Rework,
    int Rejected,
    DateTimeOffset RecordedAt,
    int? Reverses,
    int? ReversedBy,
    string? Reason);

/// <summary>The production order a work order was issued from.</summary>
public sealed record WorkOrderProductionOrder(Guid Id, int Number);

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
    /// Saves what came back. Another save of the same work order since it was loaded moved its
    /// revision in the database, so this one changes nothing and says so (ADR 0035).
    /// </summary>
    public static async Task<Result> SaveAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ProductionErrors.WorkOrderChanged;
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

    /// <summary>Every work order of the production order for the part: what has been given out of it so far.</summary>
    public static Task<List<WorkOrder>> IssuedAsync(IAppDbContext db, Guid productionOrderId, Guid partId, CancellationToken cancellationToken) =>
        db.WorkOrders.AsNoTracking()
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

    public static async Task<WorkOrderDetails> DetailsAsync(IAppDbContext db, WorkOrder workOrder, CancellationToken cancellationToken)
    {
        var order = await db.ProductionOrders.AsNoTracking()
            .Where(o => o.Id == workOrder.ProductionOrderId)
            .Select(o => new { o.Id, o.Number, o.ProductId })
            .SingleAsync(cancellationToken);

        var product = await db.Products.AsNoTracking().SingleAsync(p => p.Id == order.ProductId, cancellationToken);

        // Parts and contractors are never deleted, so both are always found.
        var part = (await ModelParts.InOrderAsync(db, order.ProductId, cancellationToken)).Single(p => p.Id == workOrder.PartId);
        var contractor = await ContractorAsync(db, workOrder.ContractorId, cancellationToken);

        var rows = workOrder.Deliveries;
        var numbers = rows.ToDictionary(row => row.Id, row => row.Number);
        var reversedBy = rows.Where(row => row.IsReversal).ToDictionary(row => row.ReversesId!.Value, row => row.Number);
        var deliveries = rows
            .Select(row => new WorkOrderDeliveryDetails(
                row.Id,
                row.Number,
                row.Accepted,
                row.Rework,
                row.Rejected,
                row.RecordedAt,
                row.ReversesId is { } reverses ? numbers[reverses] : null,
                reversedBy.TryGetValue(row.Id, out var reversal) ? reversal : null,
                row.Reason))
            .ToList();

        return new WorkOrderDetails(
            workOrder.Id,
            workOrder.Number,
            workOrder.Revision,
            new WorkOrderProductionOrder(order.Id, order.Number),
            new OrderModel(product.Id, product.Number, product.PersianName, product.IsActive),
            part,
            contractor!.Contractor,
            workOrder.Quantity,
            workOrder.Rate.Amount,
            workOrder.ModelRate.Amount,
            workOrder.IssuedAt,
            workOrder.DueOn,
            workOrder.Accepted,
            workOrder.Rejected,
            workOrder.Outstanding,
            workOrder.ReworkOutstanding,
            deliveries);
    }
}

/// <summary>A contractor as issuing reads him: his name and flag, and the stages he does.</summary>
internal sealed record IssuingContractor(WorkOrderContractor Contractor, IReadOnlyList<Guid> StageIds);
