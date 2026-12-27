using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.RecordMoneyMovement;

/// <summary>
/// Money that came into an account or went out of it, typed by hand with what it was (task 7.1, ADR 0093): the day it
/// moved, and the account's revision the page was showing. Until sales and expenses are in the system this is how they
/// reach the account.
/// </summary>
public sealed record RecordMoneyMovementCommand(
    Guid AccountId, int? Revision, MoneyMovementKind? Kind, long? Amount, DateOnly? OccurredOn, string? Reason);

public sealed class RecordMoneyMovementValidator : AbstractValidator<RecordMoneyMovementCommand>
{
    public RecordMoneyMovementValidator()
    {
        RuleFor(command => command.Revision).AccountRevision();
        RuleFor(command => command.Kind).NotNull().Must(kind => kind is MoneyMovementKind.In or MoneyMovementKind.Out);
        RuleFor(command => command.Amount).Amount();
        RuleFor(command => command.OccurredOn).NotNull();
        RuleFor(command => command.Reason).Reason();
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

        var movement = MoneyMovement.ForTyped(
            account.Value,
            command.Kind!.Value,
            Money.Rial(command.Amount!.Value),
            command.OccurredOn!.Value,
            command.Reason,
            revision + 1,
            clock.Today,
            clock.UtcNow);

        return movement.IsFailure
            ? movement.Error
            : await MoneyAccountRecords.SaveAsync(db, movement.Value, otherSide: null, cancellationToken);
    }
}
