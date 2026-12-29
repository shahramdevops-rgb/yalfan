using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Security;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Application.Identity.GetCurrentCustomer;

public sealed record GetCurrentCustomerQuery;

/// <summary>Who is logged in at the store, as he knows himself: his number (ADR 0099).</summary>
public sealed record CustomerDetails(string MobileNumber);

internal sealed class GetCurrentCustomerHandler(IAppDbContext db, ICurrentCustomer current)
    : IQueryHandler<GetCurrentCustomerQuery, CustomerDetails>
{
    public async Task<Result<CustomerDetails>> Handle(GetCurrentCustomerQuery query, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.AsNoTracking()
            .SingleOrDefaultAsync(each => each.Id == current.CustomerId, cancellationToken);

        return customer is null ? IdentityErrors.CustomerSessionOver : new CustomerDetails(customer.MobileNumber.Value);
    }
}
