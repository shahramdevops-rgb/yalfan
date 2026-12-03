using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.GetOpenWork;

/// <summary>
/// Who has work (task 2.9b, the step «چه کسی کار آورده؟»): the contractors with work orders that
/// have pieces with them or are back and not settled yet.
/// </summary>
public sealed record GetOpenWorkQuery;

/// <summary>
/// One contractor and his work orders: the pieces still with him over all of them
/// (<see cref="Outstanding"/>) and of those the ones back for rework. A switched-off contractor is
/// listed too, because the pieces he was given are sewn and a delivery is not refused (ADR 0035
/// question 4). No rate or amount: the list is read when work is brought back, never to pay.
/// </summary>
public sealed record ContractorOpenWork(
    WorkOrderContractor Contractor,
    int Outstanding,
    int ReworkOutstanding,
    IReadOnlyList<OpenWorkNumber> WorkOrders);

/// <summary>
/// One of his work orders by its number, so the number on his slip finds it; with none
/// <see cref="Outstanding"/> it is back, checked, and not settled yet (its checks may still be
/// corrected).
/// </summary>
public sealed record OpenWorkNumber(Guid Id, int Number, int Outstanding, bool IsLate);

/// <summary>
/// The contractors in Persian alphabetical order (the name column's collation), each with his work
/// orders by number. Only unsettled work orders are read, a few hundred for about forty
/// contractors; which have pieces out, are cancelled or may be settled is said by the Domain from
/// their rows, as everywhere.
/// </summary>
internal sealed class GetOpenWorkHandler(IAppDbContext db, IClock clock) : IQueryHandler<GetOpenWorkQuery, IReadOnlyList<ContractorOpenWork>>
{
    public async Task<Result<IReadOnlyList<ContractorOpenWork>>> Handle(GetOpenWorkQuery query, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var withWork = (await db.WorkOrders.AsNoTracking()
                .Include(workOrder => workOrder.Deliveries)
                .Where(workOrder => workOrder.SettlementId == null)
                .ToListAsync(cancellationToken))
            .Where(workOrder => workOrder.Outstanding > 0 || workOrder.IsSettleable)
            .OrderBy(workOrder => workOrder.Number)
            .ToLookup(workOrder => workOrder.ContractorId);

        var contractorIds = withWork.Select(workOrders => workOrders.Key).ToList();
        var contractors = await db.Contractors.AsNoTracking()
            .Where(contractor => contractorIds.Contains(contractor.Id))
            .OrderBy(contractor => contractor.FullName)
            .ThenBy(contractor => contractor.Id)
            .Select(contractor => new WorkOrderContractor(contractor.Id, contractor.FullName, contractor.IsActive))
            .ToListAsync(cancellationToken);

        return contractors
            .Select(contractor => new ContractorOpenWork(
                contractor,
                withWork[contractor.Id].Sum(workOrder => workOrder.Outstanding),
                withWork[contractor.Id].Sum(workOrder => workOrder.ReworkOutstanding),
                withWork[contractor.Id]
                    .Select(workOrder => new OpenWorkNumber(workOrder.Id, workOrder.Number, workOrder.Outstanding, workOrder.IsLateOn(today)))
                    .ToList()))
            .ToList();
    }
}
