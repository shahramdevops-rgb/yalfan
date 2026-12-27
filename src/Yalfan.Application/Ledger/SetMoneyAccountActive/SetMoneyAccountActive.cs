using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.SetMoneyAccountActive;

/// <summary>
/// Switches off an account the workshop no longer uses, or on again (ADR 0022). What is in it stays and is still counted,
/// since switching it off moves no money.
/// </summary>
public sealed record SetMoneyAccountActiveCommand(Guid Id, bool IsActive);

internal sealed class SetMoneyAccountActiveHandler(IAppDbContext db) : ICommandHandler<SetMoneyAccountActiveCommand, MoneyAccountDetails>
{
    public async Task<Result<MoneyAccountDetails>> Handle(SetMoneyAccountActiveCommand command, CancellationToken cancellationToken)
    {
        var account = await db.MoneyAccounts.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (account is null)
        {
            return MoneyAccountErrors.NotFound;
        }

        if (command.IsActive)
        {
            account.Activate();
        }
        else
        {
            account.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);

        return (await MoneyAccountRecords.DetailsAsync(db, account.Id, cancellationToken))!;
    }
}
