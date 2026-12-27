using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.TransferMoney;

/// <summary>
/// Money moved from this account to another of the workshop's own, such as cash drawn from the bank (task 7.1, ADR 0093),
/// with the revision of this account the page was showing. The other account's is not asked: the page does not show it,
/// and a row written there meanwhile makes nothing on this page wrong.
/// </summary>
public sealed record TransferMoneyCommand(Guid AccountId, int? Revision, Guid? ToAccountId, long? Amount, DateOnly? OccurredOn);

public sealed class TransferMoneyValidator : AbstractValidator<TransferMoneyCommand>
{
    public TransferMoneyValidator()
    {
        RuleFor(command => command.Revision).AccountRevision();
        RuleFor(command => command.ToAccountId)
            .NotEmpty()
            .Must((command, to) => to != command.AccountId).WithErrorCode(MoneyAccountErrors.SameAccount.Code);
        RuleFor(command => command.Amount).Amount();
        RuleFor(command => command.OccurredOn).NotNull();
    }
}

internal sealed class TransferMoneyHandler(IAppDbContext db, IClock clock) : ICommandHandler<TransferMoneyCommand, MoneyAccountDetails>
{
    public async Task<Result<MoneyAccountDetails>> Handle(TransferMoneyCommand command, CancellationToken cancellationToken)
    {
        var revision = command.Revision!.Value;
        var from = await MoneyAccountRecords.CheckPageAsync(db, command.AccountId, revision, cancellationToken);
        if (from.IsFailure)
        {
            return from.Error;
        }

        var to = await db.MoneyAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.ToAccountId, cancellationToken);
        if (to is null)
        {
            return MoneyAccountErrors.OtherAccountNotFound;
        }

        var transfer = MoneyMovement.ForTransfer(
            from.Value,
            revision + 1,
            to,
            await MoneyAccountRecords.RevisionAsync(db, to.Id, cancellationToken) + 1,
            Money.Rial(command.Amount!.Value),
            command.OccurredOn!.Value,
            clock.Today,
            clock.UtcNow);

        return transfer.IsFailure
            ? transfer.Error
            : await MoneyAccountRecords.SaveAsync(db, transfer.Value.Side, transfer.Value.OtherSide, cancellationToken);
    }
}
