using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.GetProductionOrder;

public sealed record GetProductionOrderQuery(Guid Id);

internal sealed class GetProductionOrderHandler(IAppDbContext db, IClock clock) : IQueryHandler<GetProductionOrderQuery, ProductionOrderDetails>
{
    public async Task<Result<ProductionOrderDetails>> Handle(GetProductionOrderQuery query, CancellationToken cancellationToken)
    {
        var order = await db.ProductionOrders.AsNoTracking()
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == query.Id, cancellationToken);
        if (order is null)
        {
            return ProductionErrors.OrderNotFound;
        }

        return await ProductionOrderRecords.DetailsAsync(db, order, clock.Today, cancellationToken);
    }
}
