using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Security;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.GetOwnWorkOrder;

/// <summary>One work order of the contractor making the request, with its rows, for his app (ADR 0047).</summary>
public sealed record GetOwnWorkOrderQuery(Guid Id);

/// <summary>
/// Finds the work order only among his own: another contractor's gets the answer of one that does
/// not exist (<see cref="ProductionErrors.WorkOrderNotFound"/>), so an id tells him nothing.
/// </summary>
internal sealed class GetOwnWorkOrderHandler(IAppDbContext db, ICurrentUser currentUser, IClock clock)
    : IQueryHandler<GetOwnWorkOrderQuery, OwnWorkOrderDetails>
{
    public async Task<Result<OwnWorkOrderDetails>> Handle(GetOwnWorkOrderQuery query, CancellationToken cancellationToken)
    {
        var contractor = await AppContractor.FindAsync(db, currentUser, cancellationToken);
        if (contractor.IsFailure)
        {
            return contractor.Error;
        }

        var workOrder = await db.WorkOrders.AsNoTracking()
            .Include(w => w.Deliveries)
            .SingleOrDefaultAsync(w => w.Id == query.Id && w.ContractorId == contractor.Value, cancellationToken);
        if (workOrder is null)
        {
            return ProductionErrors.WorkOrderNotFound;
        }

        var summary = (await OwnWorkOrders.SummariesAsync(db, [workOrder], clock.Today, cancellationToken)).Single();

        return new OwnWorkOrderDetails(summary, OwnWorkOrders.Rows(workOrder));
    }
}
