using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Parties;

namespace Yalfan.Application.Identity;

/// <summary>
/// A contractor's login account, kept in step with his profile by the contractor's own handlers,
/// in their save (ADR 0046). His number is never copied: the app reads the profile's mobile at
/// every login. Only his name and active flag are carried, and his sessions end when the number
/// changes or he is switched off.
/// </summary>
internal static class ContractorAccounts
{
    /// <summary>The account a new contractor logs in with, added to the caller's save.</summary>
    public static Result Open(IAppDbContext db, Contractor contractor)
    {
        ArgumentNullException.ThrowIfNull(contractor);

        var account = User.CreateForContractor(contractor.Id, contractor.FullName, contractor.CreatedAt);
        if (account.IsFailure)
        {
            return account.Error;
        }

        db.Users.Add(account.Value);
        return Result.Success();
    }

    /// <summary>
    /// Brings the account to the profile as it is now, in the caller's save. When his number
    /// changed or he is switched off, every session of his ends on every device, as a staff user's
    /// does (ADR 0026): the old phone may be lost or sold, and the SIM given to someone else.
    /// </summary>
    public static async Task<Result> FollowAsync(
        IAppDbContext db,
        Contractor contractor,
        bool mobileChanged,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contractor);

        // Every contractor has one: made with him, or by the migration for those made before.
        var account = await db.Users.SingleAsync(user => user.ContractorId == contractor.Id, cancellationToken);

        var renamed = account.Rename(contractor.FullName);
        if (renamed.IsFailure)
        {
            return renamed;
        }

        var switched = contractor.IsActive ? account.Activate() : account.Deactivate();
        if (switched.IsFailure)
        {
            return switched;
        }

        if (mobileChanged || !contractor.IsActive)
        {
            await UserLogin.EndAllSessionsAsync(db, account.Id, now, cancellationToken);
        }

        return Result.Success();
    }
}
