using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.RecordMoneyMovement;

/// <summary>
/// Money that came into an account or went out of it, typed by hand (task 7.1, ADR 0093): the day it moved, and the
/// account's revision the page was showing. Money that came in says what it was in <paramref name="Reason"/>, until sales
/// are in the system. Money that went out names its <paramref name="ExpenseCategoryId"/> (task 7.3, ADR 0096), and may say
/// more.
/// </summary>
public sealed record RecordMoneyMovementCommand(
    Guid AccountId,
    int? Revision,
    MoneyMovementKind? Kind,
    long? Amount,
    DateOnly? OccurredOn,
    string? Reason,
    Guid? ExpenseCategoryId);

public sealed class RecordMoneyMovementValidator : AbstractValidator<RecordMoneyMovementCommand>
{
    public RecordMoneyMovementValidator()
    {
        RuleFor(command => command.Revision).AccountRevision();
        RuleFor(command => command.Kind).NotNull().Must(kind => kind is MoneyMovementKind.In or MoneyMovementKind.Out);
        RuleFor(command => command.Amount).Amount();
        RuleFor(command => command.OccurredOn).NotNull();

        When(command => command.Kind == MoneyMovementKind.Out, () =>
        {
            RuleFor(command => command.ExpenseCategoryId).NotNull();
            RuleFor(command => command.Reason).MaximumLength(MoneyMovement.ReasonMaxLength);
        }).Otherwise(() =>
        {
            // A category of money that came in is a mistake of the caller's: told, and not left out in silence.
            RuleFor(command => command.ExpenseCategoryId).Null();
            RuleFor(command => command.Reason).Reason();
        });
    }
}

internal sealed class RecordMoneyMovementHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<RecordMoneyMovementCommand, MoneyAccountDetails>
{
    public async Task<Result<MoneyAccountDetails>> Handle(RecordMoneyMovementCommand command, CancellationToken cancellationToken)
    {
        var revision = command.Revision!.Value;
        var account = await MoneyAccountRecords.CheckPageAsync(db, command.AccountId, revision, cancellationToken);
        if (account.IsFailure)
        {
            return account.Error;
        }

        var (amount, day) = (Money.Rial(command.Amount!.Value), command.OccurredOn!.Value);
        Result<MoneyMovement> movement;
        if (command.Kind == MoneyMovementKind.In)
        {
            movement = MoneyMovement.ForIn(account.Value, amount, day, command.Reason, revision + 1, clock.Today, clock.UtcNow);
        }
        else
        {
            var category = await db.ExpenseCategories.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == command.ExpenseCategoryId, cancellationToken);
            if (category is null)
            {
                return ExpenseCategoryErrors.NotFound;
            }

            movement = MoneyMovement.ForOut(
                account.Value, category, amount, day, command.Reason, revision + 1, clock.Today, clock.UtcNow);
        }

        return movement.IsFailure
            ? movement.Error
            : await MoneyAccountRecords.SaveAsync(db, movement.Value, otherSide: null, cancellationToken);
    }
}
