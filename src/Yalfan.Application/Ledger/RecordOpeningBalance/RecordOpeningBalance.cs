using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.RecordOpeningBalance;

/// <summary>
/// What was in an account on the day it was added, written again after a wrong one was taken back, or for one first said
/// to be empty (task 7.1, ADR 0093). It is of that day whenever it is written, because the rows since are counted apart.
/// </summary>
public sealed record RecordOpeningBalanceCommand(Guid AccountId, int? Revision, long? Amount);

public sealed class RecordOpeningBalanceValidator : AbstractValidator<RecordOpeningBalanceCommand>
{
    public RecordOpeningBalanceValidator()
    {
        RuleFor(command => command.Revision).AccountRevision();
        RuleFor(command => command.Amount).Amount();
    }
}

internal sealed class RecordOpeningBalanceHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<RecordOpeningBalanceCommand, MoneyAccountDetails>
{
    public async Task<Result<MoneyAccountDetails>> Handle(RecordOpeningBalanceCommand command, CancellationToken cancellationToken)
    {
        // Asked before the page is checked, never after it, as whether a row is taken back (ADR 0039 point 13).
        var stands = await db.MoneyMovements.AnyAsync(
            movement => movement.AccountId == command.AccountId
                && movement.Kind == MoneyMovementKind.Opening
                && movement.ReversesId == null
                && !db.MoneyMovements.Any(other => other.ReversesId == movement.Id),
            cancellationToken);

        var revision = command.Revision!.Value;
        var account = await MoneyAccountRecords.CheckPageAsync(db, command.AccountId, revision, cancellationToken);
        if (account.IsFailure)
        {
            return account.Error;
        }

        if (stands)
        {
            return MoneyAccountErrors.OpeningExists;
        }

        var opening = MoneyMovement.ForOpening(account.Value, Money.Rial(command.Amount!.Value), revision + 1, clock.UtcNow);

        return opening.IsFailure
            ? opening.Error
            : await MoneyAccountRecords.SaveAsync(db, opening.Value, otherSide: null, cancellationToken);
    }
}
