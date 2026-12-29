using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Application.Identity.Login;

/// <summary>A try of a login code, judged and saved, the same at every door (ADR 0012, ADR 0099 point 12).</summary>
internal static class LoginCodeTries
{
    /// <summary>
    /// Every try counts, also those sent at the same moment: the code's row version lets one of them be saved, and the rest are judged
    /// again on the row it left. Without that, twenty at once would be twenty guesses counted as one, and the right one among
    /// them would be told by its different answer. It ends by itself: a try is judged again only
    /// because another was saved, and a code takes five at most.
    /// The right code is used up here, before the session is made, so of two requests with it one goes on. Should the API stop
    /// between the two, the person asks for another code.
    /// </summary>
    public static async Task<Result> TryCodeAsync(
        this IAppDbContext db, OtpCode otp, string typed, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var code = LoginCodeRules.Normalize(typed);
        while (true)
        {
            var verified = otp.Verify(code, now);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return verified;
            }
            catch (DbUpdateConcurrencyException conflict)
            {
                await conflict.Entries.Single().ReloadAsync(cancellationToken);
            }
        }
    }
}
