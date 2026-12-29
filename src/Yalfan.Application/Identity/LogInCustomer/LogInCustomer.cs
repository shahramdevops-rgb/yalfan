using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Validation;
using Yalfan.Application.Identity.Login;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Parties;

namespace Yalfan.Application.Identity.LogInCustomer;

public sealed record LogInCustomerCommand(string? MobileNumber, string? Code);

/// <summary>The session's secret, for the store's server to keep in the customer's browser, and when it is over.</summary>
public sealed record CustomerSessionStarted(string Token, DateTimeOffset ExpiresAt);

public sealed class LogInCustomerValidator : AbstractValidator<LogInCustomerCommand>
{
    public LogInCustomerValidator()
    {
        RuleFor(command => command.MobileNumber).MustBeMobileNumber();
        RuleFor(command => command.Code).MustBeLoginCode();
    }
}

/// <summary>
/// Checks the newest code sent from the store to this number and starts a session (ADR 0099). The first right code makes the
/// customer: until then the number was only typed. The code's own rules are the other doors' (ADR 0012).
/// </summary>
internal sealed class LogInCustomerHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<LogInCustomerCommand, CustomerSessionStarted>
{
    public async Task<Result<CustomerSessionStarted>> Handle(LogInCustomerCommand command, CancellationToken cancellationToken)
    {
        var mobile = MobileNumber.Create(command.MobileNumber).Value;
        var now = clock.UtcNow;

        // Only the newest code counts, and only one of this door: a staff user's code is found by his account.
        var otp = await db.OtpCodes
            .Where(code => code.UserId == null && code.MobileNumber == mobile)
            .OrderByDescending(code => code.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (otp is null)
        {
            return IdentityErrors.OtpExpired;
        }

        var tried = await db.TryCodeAsync(otp, command.Code!, now, cancellationToken);
        if (tried.IsFailure)
        {
            return tried.Error;
        }

        // One request at most is here with this code, so one customer is made of his number.
        var customer = await db.Customers.SingleOrDefaultAsync(each => each.MobileNumber == mobile, cancellationToken);
        if (customer is null)
        {
            customer = Customer.Register(mobile, now);
            db.Customers.Add(customer);
        }

        var token = SecretToken.New();
        var session = CustomerSession.Start(customer.Id, SecretToken.Hash(token), now);
        db.CustomerSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        return new CustomerSessionStarted(token, session.ExpiresAt);
    }
}
