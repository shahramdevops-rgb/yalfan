using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.CreateMoneyAccount;

/// <summary>
/// A new account of the workshop's own, with what is in it now (task 7.1, ADR 0093). <paramref name="OpeningBalance"/> is
/// always asked, 0 for an empty one: without it the system's number would never be the bank's, and nothing would say why.
/// </summary>
public sealed record CreateMoneyAccountCommand(string? Name, MoneyAccountKind? Kind, long? OpeningBalance);

public sealed class CreateMoneyAccountValidator : AbstractValidator<CreateMoneyAccountCommand>
{
    public CreateMoneyAccountValidator()
    {
        RuleFor(command => command.Name).MoneyAccountName();
        RuleFor(command => command.Kind).MoneyAccountKind();
        RuleFor(command => command.OpeningBalance)
            .NotNull()
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(MoneyMovement.MaxAmount).WithErrorCode(LedgerErrors.AmountTooLarge.Code);
    }
}

internal sealed class CreateMoneyAccountHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<CreateMoneyAccountCommand, MoneyAccountDetails>
{
    public async Task<Result<MoneyAccountDetails>> Handle(CreateMoneyAccountCommand command, CancellationToken cancellationToken)
    {
        var created = MoneyAccount.Create(command.Name, command.Kind!.Value, clock.Today);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var account = created.Value;
        if (await MoneyAccountNames.TakenAsync(db, account.Name, exceptId: null, cancellationToken))
        {
            return MoneyAccountErrors.NameTaken;
        }

        db.MoneyAccounts.Add(account);

        // An empty account has no row, as it has nothing to add up.
        if (command.OpeningBalance is > 0)
        {
            var opening = MoneyMovement.ForOpening(account, Money.Rial(command.OpeningBalance.Value), number: 1, clock.UtcNow);
            if (opening.IsFailure)
            {
                return opening.Error;
            }

            db.MoneyMovements.Add(opening.Value);
        }

        await db.SaveChangesAsync(cancellationToken);

        return (await MoneyAccountRecords.DetailsAsync(db, account.Id, cancellationToken))!;
    }
}
