using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Security;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Production.GetOwnWorkOrders;

/// <summary>
/// The work orders of the contractor making the request, for his app (ADR 0047). It names no
/// contractor: he is the token's, found and checked active on every request.
/// </summary>
public sealed record GetOwnWorkOrdersQuery;

internal sealed class GetOwnWorkOrdersHandler(IAppDbContext db, ICurrentUser currentUser, IClock clock)
    : IQueryHandler<GetOwnWorkOrdersQuery, OwnWork>
{
    public async Task<Result<OwnWork>> Handle(GetOwnWorkOrdersQuery query, CancellationToken cancellationToken)
    {
        var contractor = await AppContractor.FindAsync(db, currentUser, cancellationToken);
        if (contractor.IsFailure)
        {
            return contractor.Error;
        }

        var workOrders = await db.WorkOrders.AsNoTracking()
            .Include(workOrder => workOrder.Deliveries)
            .Where(workOrder => workOrder.ContractorId == contractor.Value)
            .OrderByDescending(workOrder => workOrder.Number)
            .ToListAsync(cancellationToken);

        return new OwnWork(await OwnWorkOrders.SummariesAsync(db, workOrders, clock.Today, cancellationToken));
    }
}
