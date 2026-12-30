using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Security;
using Yalfan.Domain.Common;
using Yalfan.Domain.Sales;

namespace Yalfan.Application.Sales.GetOwnOrder;

/// <summary>One of the logged-in customer's own orders, by its number.</summary>
public sealed record GetOwnOrderQuery(int Number);

internal sealed class GetOwnOrderHandler(IAppDbContext db, ICurrentCustomer customer) : IQueryHandler<GetOwnOrderQuery, OwnOrder>
{
    public async Task<Result<OwnOrder>> Handle(GetOwnOrderQuery query, CancellationToken cancellationToken)
    {
        // His alone, found by his session: another's number answers as one there is not.
        var order = await db.SalesOrders.AsNoTracking()
            .Include(each => each.Lines)
            .SingleOrDefaultAsync(each => each.Number == query.Number && each.CustomerId == customer.CustomerId, cancellationToken);

        return order is null ? SalesErrors.OrderNotFound : await OwnOrders.DetailsAsync(db, order, cancellationToken);
    }
}
