using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>
/// A work order as the panel shows it (ADR 0003): what was given, to whom, how many, at which
/// rate and by when. <see cref="Rate"/> is what each accepted piece is paid, copied on the day of
/// issue; <see cref="ModelRate"/> is the model's rate for the part on that day, so another rate
/// reads as such. Amounts are in Rial. <see cref="Revision"/> goes back with every later change
/// (deliveries, task 2.3).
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
    DateOnly DueOn);

/// <summary>The production order a work order was issued from.</summary>
public sealed record WorkOrderProductionOrder(Guid Id, int Number);

/// <summary>A contractor as a work order names him, with his active flag (ADR 0022).</summary>
public sealed record WorkOrderContractor(Guid Id, string FullName, bool IsActive);

/// <summary>Reads what issuing a work order needs, and answers a work order as the panel shows it.</summary>
internal static class WorkOrderRecords
{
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
            workOrder.DueOn);
    }
}

/// <summary>A contractor as issuing reads him: his name and flag, and the stages he does.</summary>
internal sealed record IssuingContractor(WorkOrderContractor Contractor, IReadOnlyList<Guid> StageIds);
