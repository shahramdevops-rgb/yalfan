using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.GetContractorJobs;

/// <summary>
/// The work a contractor can be given (task 2.9, the step «چه کاری؟»): each open order's outside
/// parts of his kinds of work that still have pieces to give out.
/// </summary>
public sealed record GetContractorJobsQuery(Guid ContractorId);

/// <summary>
/// The contractor, with his active flag (a switched-off one is given nothing, ADR 0003 point 8),
/// and his jobs, oldest order first and each order's parts in the model's order (decided on the
/// plan of 2.9: the oldest order is most often the most pressing, and its due date is optional).
/// </summary>
public sealed record ContractorJobs(WorkOrderContractor Contractor, IReadOnlyList<ContractorJob> Jobs);

/// <summary>
/// One part of one open order he can sew: <see cref="PiecesLeft"/> to give out, and whether the
/// part has a rate today (<see cref="HasRate"/>). A part with none is still listed, so the page can
/// say that its work order is refused until the rate is written on the model's page (ADR 0003
/// point 8); the amount itself is read by the rate step.
/// </summary>
public sealed record ContractorJob(JobOrder Order, OrderModel Product, PartSummary Part, int PiecesLeft, bool HasRate);

/// <summary>The production order a job is on: its number and its due date, if any.</summary>
public sealed record JobOrder(Guid Id, int Number, DateOnly? DueOn);

/// <summary>
/// Reads what issuing would accept, so the page offers nothing it then refuses: an open order, an
/// outside part switched on, a kind of work he has ticked, pieces left. A deactivated model or
/// kind of work does not hide a job, as it does not refuse its work order (ADR 0003, decided on
/// the plan of 2.2). The workshop has a few dozen open orders, so they are read whole and the
/// pieces left are counted by the Domain, as issuing counts them.
/// </summary>
internal sealed class GetContractorJobsHandler(IAppDbContext db, IClock clock) : IQueryHandler<GetContractorJobsQuery, ContractorJobs>
{
    public async Task<Result<ContractorJobs>> Handle(GetContractorJobsQuery query, CancellationToken cancellationToken)
    {
        var contractor = await WorkOrderRecords.ContractorAsync(db, query.ContractorId, cancellationToken);
        if (contractor is null)
        {
            return ProductionErrors.ContractorNotFound;
        }

        var orders = await db.ProductionOrders.AsNoTracking()
            .Include(order => order.Lines)
            .Where(order => order.Status == ProductionOrderStatus.Open)
            .OrderBy(order => order.Number)
            .ToListAsync(cancellationToken);

        var productIds = orders.Select(order => order.ProductId).Distinct().ToList();
        var stageIds = contractor.StageIds;
        var parts = await db.ProductParts.AsNoTracking()
            .Where(part => productIds.Contains(part.ProductId)
                && part.Place == PartPlace.Outside
                && part.IsActive
                && part.StageId != null
                && stageIds.Contains(part.StageId.Value))
            .ToListAsync(cancellationToken);
        if (parts.Count == 0)
        {
            return new ContractorJobs(contractor.Contractor, []);
        }

        var partIds = parts.Select(part => part.Id).ToList();
        var orderIds = orders.Select(order => order.Id).ToList();
        var issued = (await db.WorkOrders.AsNoTracking()
                .Include(workOrder => workOrder.Deliveries)
                .Where(workOrder => orderIds.Contains(workOrder.ProductionOrderId) && partIds.Contains(workOrder.PartId))
                .ToListAsync(cancellationToken))
            .ToLookup(workOrder => (workOrder.ProductionOrderId, workOrder.PartId));

        var today = clock.Today;
        var rates = await db.PieceRates.AsNoTracking()
            .Where(rate => partIds.Contains(rate.PartId) && rate.StartsOn <= today)
            .ToListAsync(cancellationToken);
        var hasRate = partIds.Where(partId => RateCard.InForceOn(rates, partId, today) is not null).ToHashSet();

        var products = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(
                product => product.Id,
                product => new OrderModel(product.Id, product.Number, product.PersianName, product.IsActive),
                cancellationToken);

        var partStageIds = parts.Select(part => part.StageId!.Value).Distinct().ToList();
        var stages = await db.Stages.AsNoTracking()
            .Where(stage => partStageIds.Contains(stage.Id))
            .Select(stage => new StageSummary(stage.Id, stage.Name, stage.IsActive))
            .ToDictionaryAsync(stage => stage.Id, cancellationToken);

        var partsOfModel = parts.ToLookup(part => part.ProductId);
        var jobs = new List<ContractorJob>();
        foreach (var order in orders)
        {
            foreach (var part in ProductPart.InOrder(partsOfModel[order.ProductId]))
            {
                var left = order.PiecesLeft(part, issued[(order.Id, part.Id)].ToList());
                if (left <= 0)
                {
                    continue;
                }

                jobs.Add(new ContractorJob(
                    new JobOrder(order.Id, order.Number, order.DueOn),
                    products[order.ProductId],
                    new PartSummary(part.Id, part.Name, part.Place, stages[part.StageId!.Value], part.IsActive),
                    left,
                    hasRate.Contains(part.Id)));
            }
        }

        return new ContractorJobs(contractor.Contractor, jobs);
    }
}
