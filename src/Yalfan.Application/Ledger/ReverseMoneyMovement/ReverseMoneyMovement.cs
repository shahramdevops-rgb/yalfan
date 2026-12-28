using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.ReverseMoneyMovement;

/// <summary>
/// A row of an account taken back, with why and the account's revision the page was showing (task 7.1, ADR 0093). Both rows
/// stay. A transfer is taken back in both its accounts at once, from the page of either; a contractor's payment only in the
/// contractor's account, which takes its row here back with it (task 7.1c).
/// </summary>
public sealed record ReverseMoneyMovementCommand(Guid AccountId, Guid MovementId, int? Revision, string? Reason);

public sealed class ReverseMoneyMovementValidator : AbstractValidator<ReverseMoneyMovementCommand>
{
    public ReverseMoneyMovementValidator()
    {
        RuleFor(command => command.Revision).AccountRevision();
        RuleFor(command => command.Reason).Reason();
    }
}

internal sealed class ReverseMoneyMovementHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<ReverseMoneyMovementCommand, MoneyAccountDetails>
{
    public async Task<Result<MoneyAccountDetails>> Handle(ReverseMoneyMovementCommand command, CancellationToken cancellationToken)
    {
        // Asked before the page is checked, never after it (ADR 0039 point 13): the row that took this one back has moved
        // the revision read below, so a stale page is told the account changed and loads it again.
        var isTakenBack = await db.MoneyMovements.AnyAsync(movement => movement.ReversesId == command.MovementId, cancellationToken);

        var revision = command.Revision!.Value;
        var account = await MoneyAccountRecords.CheckPageAsync(db, command.AccountId, revision, cancellationToken);
        if (account.IsFailure)
        {
            return account.Error;
        }

        // Another account's row is not found: an account's page reaches only its own.
        var movement = await db.MoneyMovements.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == command.MovementId && x.AccountId == command.AccountId, cancellationToken);
        if (movement is null)
        {
            return MoneyAccountErrors.MovementNotFound;
        }

        if (movement.Kind == MoneyMovementKind.Payment)
        {
            return MoneyAccountErrors.PaymentNotReversible;
        }

        if (isTakenBack)
        {
            return MoneyAccountErrors.MovementReversed;
        }

        if (movement.TransferId is null)
        {
            var reversal = movement.TakeBack(command.Reason, revision + 1, clock.UtcNow);

            return reversal.IsFailure
                ? reversal.Error
                : await MoneyAccountRecords.SaveAsync(db, reversal.Value, otherSide: null, cancellationToken);
        }

        var otherSide = await db.MoneyMovements.AsNoTracking()
            .SingleAsync(x => x.TransferId == movement.TransferId && x.Id != movement.Id, cancellationToken);
        var back = new MoneyTransfer(movement, otherSide).TakeBack(
            command.Reason,
            revision + 1,
            await MoneyAccountRecords.RevisionAsync(db, otherSide.AccountId, cancellationToken) + 1,
            clock.UtcNow);

        return back.IsFailure
            ? back.Error
            : await MoneyAccountRecords.SaveAsync(db, back.Value.Side, back.Value.OtherSide, cancellationToken);
    }
}
