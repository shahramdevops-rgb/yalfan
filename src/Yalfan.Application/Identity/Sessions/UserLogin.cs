using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Application.Identity.Sessions;

/// <summary>Who may log in with a number at each door, who may renew, and ending a user's sessions.</summary>
internal static class UserLogin
{
    /// <summary>The roles the panel opens for; the others log in elsewhere.</summary>
    public static readonly IReadOnlyList<Role> StaffRoles = [Role.Owner, Role.Manager, Role.Operator];

    /// <summary>
    /// The active account this door opens for with this number, at most one.
    /// <list type="bullet">
    /// <item>The panel: a staff user holding the number, switched on. Numbers are unique among
    /// staff users' numbers.</item>
    /// <item>The app: the account of the active contractor whose profile carries the number, read
    /// there now, never copied (ADR 0046). Mobiles are unique among contractors.</item>
    /// </list>
    /// </summary>
    public static IQueryable<User> HoldingNumber(IAppDbContext db, LoginDoor door, MobileNumber mobile) => door switch
    {
        LoginDoor.Panel => db.Users.Where(user =>
            StaffRoles.Contains(user.Role)
            && user.IsActive
            && user.LoginNumbers.Any(number => number.MobileNumber == mobile && number.IsActive)),
        LoginDoor.App => db.Users.Where(user =>
            user.Role == Role.Contractor
            && user.IsActive
            && db.Contractors.Any(contractor =>
                contractor.Id == user.ContractorId && contractor.IsActive && contractor.MobileNumber == mobile)),
        _ => throw new ArgumentOutOfRangeException(nameof(door), door, null),
    };

    /// <summary>
    /// Whether this user may renew this session at this door: the number it was opened with must
    /// still open the door for him, as at a login. At the panel: a staff user, active, holding that
    /// number switched on. At the app: his account active, his contractor active and still carrying
    /// that mobile. So the profile and the numbers decide at every renewal, and a session never
    /// outlives its number, even one opened at the instant the number was changed or switched off,
    /// which the revocation in that save cannot see (ADR 0046 point 9; the review of 10.2).
    /// </summary>
    public static async Task<bool> MayRenewAsync(
        IAppDbContext db,
        LoginDoor door,
        User user,
        RefreshToken token,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(token);

        if (!user.IsActive)
        {
            return false;
        }

        var mobile = token.MobileNumber;
        return door switch
        {
            LoginDoor.Panel => StaffRoles.Contains(user.Role)
                && user.LoginNumbers.Any(number => number.MobileNumber == mobile && number.IsActive),
            LoginDoor.App => user.IsContractorAccount
                && await db.Contractors.AnyAsync(
                    contractor => contractor.Id == user.ContractorId && contractor.IsActive && contractor.MobileNumber == mobile,
                    cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(door), door, null),
        };
    }

    /// <summary>
    /// Revokes every session of the user, on every device, in the caller's save. His open pages
    /// keep their access token until it expires (at most ten minutes, ADR 0026), then cannot renew.
    /// </summary>
    public static async Task EndAllSessionsAsync(IAppDbContext db, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = await db.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.Revoke(now);
        }
    }
}
