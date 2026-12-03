using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.GetOpenWorkOrders;

/// <summary>
/// A contractor's work orders that still have pieces with him (task 2.9): shown under his jobs
/// when he is given work, and where the work he brought back is picked (task 2.9b).
/// </summary>
public sealed record GetOpenWorkOrdersQuery(Guid ContractorId);

/// <summary>
/// The contractor and his open work orders, the one due first at the top (late ones first, then
/// the most pressing), the number breaking a tie. <see cref="Finished"/> are those all back and not
/// settled yet, the newest first: nothing more comes back on them, but a wrong check of theirs may
/// still be corrected, so they stay within reach until they are settled (decided on the plan of 2.9b).
/// </summary>
public sealed record OpenWorkOrders(
    WorkOrderContractor Contractor,
    IReadOnlyList<OpenWorkOrder> WorkOrders,
    IReadOnlyList<OpenWorkOrder> Finished);

/// <summary>
/// One work order of his: what it is, how many were given, how many are still
/// with him (<see cref="Outstanding"/>) and of them back for rework, the day due, and whether that
/// day has passed by the workshop's today (<see cref="IsLate"/>, the rule of ADR 0042). No rate or
/// amount: the list is read when work is given or brought back, never to pay.
/// </summary>
public sealed record OpenWorkOrder(
    Guid Id,
    int Number,
    WorkOrderProductionOrder ProductionOrder,
    OrderModel Product,
    PartSummary Part,
    int Quantity,
    int Outstanding,
    int ReworkOutstanding,
    DateOnly DueOn,
    bool IsLate);

/// <summary>
/// A settled work order has nothing with him (ADR 0040), so only the unsettled ones are read, with
/// their rows; a contractor has a handful of those between settlements. Which of them still has
/// pieces out, is cancelled (it has none) or may be settled is said by the Domain from the rows.
/// </summary>
internal sealed class GetOpenWorkOrdersHandler(IAppDbContext db, IClock clock) : IQueryHandler<GetOpenWorkOrdersQuery, OpenWorkOrders>
{
    public async Task<Result<OpenWorkOrders>> Handle(GetOpenWorkOrdersQuery query, CancellationToken cancellationToken)
    {
        var contractor = await WorkOrderRecords.ContractorAsync(db, query.ContractorId, cancellationToken);
        if (contractor is null)
        {
            return ProductionErrors.ContractorNotFound;
        }

        var today = clock.Today;
        var unsettled = await db.WorkOrders.AsNoTracking()
            .Include(workOrder => workOrder.Deliveries)
            .Where(workOrder => workOrder.ContractorId == query.ContractorId && workOrder.SettlementId == null)
            .ToListAsync(cancellationToken);
        var open = unsettled
            .Where(workOrder => workOrder.Outstanding > 0)
            .OrderBy(workOrder => workOrder.DueOn)
            .ThenBy(workOrder => workOrder.Number)
            .ToList();
        var finished = unsettled
            .Where(workOrder => workOrder.IsSettleable)
            .OrderByDescending(workOrder => workOrder.Number)
            .ToList();

        List<WorkOrder> shown = [.. open, .. finished];
        if (shown.Count == 0)
        {
            return new OpenWorkOrders(contractor.Contractor, [], []);
        }

        var orderIds = shown.Select(workOrder => workOrder.ProductionOrderId).Distinct().ToList();
        var orders = await db.ProductionOrders.AsNoTracking()
            .Where(order => orderIds.Contains(order.Id))
            .Select(order => new { order.Id, order.Number, order.ProductId, order.Status })
            .ToDictionaryAsync(order => order.Id, cancellationToken);

        var productIds = orders.Values.Select(order => order.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(
                product => product.Id,
                product => new OrderModel(product.Id, product.Number, product.PersianName, product.IsActive),
                cancellationToken);

        var partIds = shown.Select(workOrder => workOrder.PartId).Distinct().ToList();
        var parts = await db.ProductParts.AsNoTracking()
            .Where(part => partIds.Contains(part.Id))
            .ToListAsync(cancellationToken);
        var stageIds = parts.Select(part => part.StageId).OfType<Guid>().Distinct().ToList();
        var stages = await db.Stages.AsNoTracking()
            .Where(stage => stageIds.Contains(stage.Id))
            .Select(stage => new StageSummary(stage.Id, stage.Name, stage.IsActive))
            .ToDictionaryAsync(stage => stage.Id, cancellationToken);

        // Orders, models, parts and stages are never deleted, so each is always found.
        var summaries = parts.ToDictionary(
            part => part.Id,
            part => new PartSummary(part.Id, part.Name, part.Place, part.StageId is { } stageId ? stages[stageId] : null, part.IsActive));

        OpenWorkOrder Row(WorkOrder workOrder)
        {
            var order = orders[workOrder.ProductionOrderId];
            return new OpenWorkOrder(
                workOrder.Id,
                workOrder.Number,
                new WorkOrderProductionOrder(order.Id, order.Number, order.Status == ProductionOrderStatus.Closed),
                products[order.ProductId],
                summaries[workOrder.PartId],
                workOrder.Quantity,
                workOrder.Outstanding,
                workOrder.ReworkOutstanding,
                workOrder.DueOn,
                workOrder.IsLateOn(today));
        }

        return new OpenWorkOrders(contractor.Contractor, open.Select(Row).ToList(), finished.Select(Row).ToList());
    }
}
