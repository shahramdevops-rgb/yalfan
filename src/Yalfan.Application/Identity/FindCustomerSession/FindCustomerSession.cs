using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Application.Identity.FindCustomerSession;

public sealed record FindCustomerSessionQuery(string Token);

public sealed record CustomerSessionFound(Guid CustomerId, Guid SessionId);

/// <summary>Whose login a secret is, while it is open; asked on every request of the customer's door (ADR 0099).</summary>
internal sealed class FindCustomerSessionHandler(IAppDbContext db, IClock clock)
    : IQueryHandler<FindCustomerSessionQuery, CustomerSessionFound>
{
    public async Task<Result<CustomerSessionFound>> Handle(FindCustomerSessionQuery query, CancellationToken cancellationToken)
    {
        var hash = SecretToken.Hash(query.Token);
        var now = clock.UtcNow;
        var found = await db.CustomerSessions.AsNoTracking()
            .Where(session => session.TokenHash == hash && session.EndedAt == null && session.ExpiresAt > now)
            .Select(session => new CustomerSessionFound(session.CustomerId, session.Id))
            .SingleOrDefaultAsync(cancellationToken);

        return found is null ? IdentityErrors.CustomerSessionOver : found;
    }
}
