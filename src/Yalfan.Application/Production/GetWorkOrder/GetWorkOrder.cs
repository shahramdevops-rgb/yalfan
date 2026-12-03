using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.GetWorkOrder;

public sealed record GetWorkOrderQuery(Guid Id);

internal sealed class GetWorkOrderHandler(IAppDbContext db, IClock clock) : IQueryHandler<GetWorkOrderQuery, WorkOrderDetails>
{
    public async Task<Result<WorkOrderDetails>> Handle(GetWorkOrderQuery query, CancellationToken cancellationToken)
    {
        var workOrder = await db.WorkOrders.AsNoTracking()
            .Include(w => w.Deliveries)
            .SingleOrDefaultAsync(w => w.Id == query.Id, cancellationToken);
        if (workOrder is null)
        {
            return ProductionErrors.WorkOrderNotFound;
        }

        return await WorkOrderRecords.DetailsAsync(db, workOrder, clock.Today, cancellationToken);
    }
}
