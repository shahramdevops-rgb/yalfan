using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.UpdateMoneyAccount;

/// <summary>
/// Renames an account or puts its kind right (task 7.1, ADR 0093). The last save stands, as in the lists (Q.13): neither is
/// a count or money, and its rows are not touched.
/// </summary>
public sealed record UpdateMoneyAccountCommand(Guid Id, string? Name, MoneyAccountKind? Kind);

public sealed class UpdateMoneyAccountValidator : AbstractValidator<UpdateMoneyAccountCommand>
{
    public UpdateMoneyAccountValidator()
    {
        RuleFor(command => command.Name).MoneyAccountName();
        RuleFor(command => command.Kind).MoneyAccountKind();
    }
}

internal sealed class UpdateMoneyAccountHandler(IAppDbContext db) : ICommandHandler<UpdateMoneyAccountCommand, MoneyAccountDetails>
{
    public async Task<Result<MoneyAccountDetails>> Handle(UpdateMoneyAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await db.MoneyAccounts.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (account is null)
        {
            return MoneyAccountErrors.NotFound;
        }

        var described = account.Describe(command.Name, command.Kind!.Value);
        if (described.IsFailure)
        {
            return described.Error;
        }

        if (await MoneyAccountNames.TakenAsync(db, account.Name, account.Id, cancellationToken))
        {
            return MoneyAccountErrors.NameTaken;
        }

        await db.SaveChangesAsync(cancellationToken);

        return (await MoneyAccountRecords.DetailsAsync(db, account.Id, cancellationToken))!;
    }
}
