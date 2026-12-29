using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Validation;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Application.Identity.Login;

/// <summary>The door is the route's, set by the endpoint, never read from the body.</summary>
public sealed record LoginCommand(string? MobileNumber, string? Code, LoginDoor Door);

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(command => command.MobileNumber).MustBeMobileNumber();
        RuleFor(command => command.Code).MustBeLoginCode();
    }
}

/// <summary>
/// Checks the newest code sent to this number and starts a session. A code sent to another of
/// the user's numbers does not count (ADR 0026): a code taken on a stolen phone before its
/// number was switched off must not work with the owner's other number. Nor does a code of the
/// other door: a code belongs to the account it was sent for, and each door finds only its own
/// account for a number (ADR 0046).
/// </summary>
internal sealed class LoginHandler(IAppDbContext db, SessionIssuer sessions, IClock clock)
    : ICommandHandler<LoginCommand, AuthSession>
{
    public async Task<Result<AuthSession>> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var mobile = MobileNumber.Create(command.MobileNumber).Value;

        // A number with no account at this door gets the answer of an account with no usable code,
        // which is what almost every number with one would get: a try then tells only a number that
        // was just sent a code from the others, and its holder has the SMS (ADR 0046 point 8; the
        // review of 10.2). Answered «wrong code», as it was until 10.2, a list of numbers tried with
        // any code told staff and contractors from strangers, silently.
        var user = await UserLogin.HoldingNumber(db, command.Door, mobile).SingleOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            return IdentityErrors.OtpExpired;
        }

        // Only the newest code counts: asking for a new code silently retires the older ones.
        var otp = await db.OtpCodes
            .Where(code => code.UserId == user.Id && code.MobileNumber == mobile)
            .OrderByDescending(code => code.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (otp is null)
        {
            return IdentityErrors.OtpExpired;
        }

        // Of two requests with the same right code one goes on; the other finds the code used.
        var tried = await db.TryCodeAsync(otp, command.Code!, clock.UtcNow, cancellationToken);
        if (tried.IsFailure)
        {
            return tried.Error;
        }

        var session = sessions.Start(user, command.Door, mobile);
        await db.SaveChangesAsync(cancellationToken);
        return session;
    }
}
