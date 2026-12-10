using Microsoft.EntityFrameworkCore;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Application.Common.Security;

/// <summary>
/// The contractor an app request is from (ADR 0046, ADR 0047): found from the token's user on every
/// request, never from the route or the body, so no app route can be pointed at another
/// contractor's rows. The token carries no contractor id, and he is checked active here, so a
/// contractor switched off is cut at once, not when his ten-minute token runs out.
/// </summary>
internal static class AppContractor
{
    /// <summary>
    /// The id of the active contractor whose account made the request, or
    /// <see cref="IdentityErrors.ContractorInactive"/>. The account follows his flag (ADR 0046
    /// point 4); both are asked, so the two falling out of step never opens the door.
    /// </summary>
    public static async Task<Result<Guid>> FindAsync(IAppDbContext db, ICurrentUser currentUser, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return IdentityErrors.ContractorInactive;
        }

        var contractorId = await db.Users.AsNoTracking()
            .Where(user => user.Id == userId && user.Role == Role.Contractor && user.IsActive)
            .Where(user => db.Contractors.Any(contractor => contractor.Id == user.ContractorId && contractor.IsActive))
            .Select(user => user.ContractorId)
            .SingleOrDefaultAsync(cancellationToken);

        return contractorId is { } id ? id : IdentityErrors.ContractorInactive;
    }
}
