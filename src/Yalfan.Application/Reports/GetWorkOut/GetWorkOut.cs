using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Reports.GetWorkOut;

/// <summary>Work not returned and overdue (task 2.11, ADR 0043): every work order with pieces still out.</summary>
public sealed record GetWorkOutQuery;

/// <summary>
/// A work order with pieces still with its contractor: what it holds of the order
/// (<see cref="Given"/>, less any taken back), the pieces still with him
/// (<see cref="Outstanding"/>, rework included) and of those the ones sent back to be fixed, the
/// day it was due back, and how many days late it is on the workshop's today, zero when it is not
/// (<see cref="Domain.Production.WorkOrder.DaysLateOn"/>, the order's progress's rule). No rate or
/// amount: it is read to call the contractor, not to pay him.
/// </summary>
public sealed record WorkOrderOut(
    Guid Id,
    int Number,
    ReportContractor Contractor,
    ReportModel Product,
    ReportPart Part,
    int Given,
    int Outstanding,
    int ReworkOutstanding,
    DateOnly DueOn,
    int DaysLate);

/// <summary>
/// The late ones first, the most days late at the top, then the rest by the day they are due, then
/// by number, because the manager calls about one slip at a time (ADR 0043 point 5). Only unsettled
/// work orders are read, a few hundred, with their rows: the pieces out and the rework are the
/// Domain's own counts, the ones the pay and the settlement read (as `open-work` does, task 2.9b).
/// A settled or cancelled work order has nothing out, so it is never listed.
/// </summary>
internal sealed class GetWorkOutHandler(IAppDbContext db, IClock clock) : IQueryHandler<GetWorkOutQuery, IReadOnlyList<WorkOrderOut>>
{
    public async Task<Result<IReadOnlyList<WorkOrderOut>>> Handle(GetWorkOutQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var workOrders = (await db.WorkOrders.AsNoTracking()
                .Include(workOrder => workOrder.Deliveries)
                .Where(workOrder => workOrder.SettlementId == null)
                .ToListAsync(cancellationToken))
            .Where(workOrder => workOrder.Outstanding > 0)
            .OrderByDescending(workOrder => workOrder.DaysLateOn(today))
            .ThenBy(workOrder => workOrder.DueOn)
            .ThenBy(workOrder => workOrder.Number)
            .ToList();
        if (workOrders.Count == 0)
        {
            return Array.Empty<WorkOrderOut>();
        }

        var contractorIds = workOrders.Select(workOrder => workOrder.ContractorId).Distinct().ToList();
        var contractors = await db.Contractors.AsNoTracking()
            .Where(contractor => contractorIds.Contains(contractor.Id))
            .ToDictionaryAsync(
                contractor => contractor.Id,
                contractor => new ReportContractor(contractor.Id, contractor.FullName, contractor.IsActive),
                cancellationToken);

        var orderIds = workOrders.Select(workOrder => workOrder.ProductionOrderId).Distinct().ToList();
        var orders = await db.ProductionOrders.AsNoTracking()
            .Where(order => orderIds.Contains(order.Id))
            .ToDictionaryAsync(order => order.Id, order => order.ProductId, cancellationToken);

        var productIds = orders.Values.Distinct().ToList();
        var products = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(
                product => product.Id,
                product => new ReportModel(product.Id, product.Number, product.PersianName),
                cancellationToken);

        var partIds = workOrders.Select(workOrder => workOrder.PartId).Distinct().ToList();
        var parts = await db.ProductParts.AsNoTracking()
            .Where(part => partIds.Contains(part.Id))
            .ToDictionaryAsync(part => part.Id, part => new ReportPart(part.Id, part.Name), cancellationToken);

        // Contractors, orders, models and parts are never deleted, so each is always found.
        return workOrders
            .Select(workOrder => new WorkOrderOut(
                workOrder.Id,
                workOrder.Number,
                contractors[workOrder.ContractorId],
                products[orders[workOrder.ProductionOrderId]],
                parts[workOrder.PartId],
                workOrder.Given,
                workOrder.Outstanding,
                workOrder.ReworkOutstanding,
                workOrder.DueOn,
                workOrder.DaysLateOn(today)))
            .ToList();
    }
}
