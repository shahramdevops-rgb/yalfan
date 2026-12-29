using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.SetExpenseReminder;

/// <summary>
/// Says from which day of each month a category's expense is reminded of while nothing is recorded on it, or takes the
/// reminder off with no day (task 7.3c, ADR 0096). It only reminds: no money is ever written by it. The last save stands,
/// as with the category's name.
/// </summary>
public sealed record SetExpenseReminderCommand(Guid Id, int? Day);

internal sealed class SetExpenseReminderHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<SetExpenseReminderCommand, ExpenseCategoryDetails>
{
    public async Task<Result<ExpenseCategoryDetails>> Handle(SetExpenseReminderCommand command, CancellationToken cancellationToken)
    {
        var category = await db.ExpenseCategories.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (category is null)
        {
            return ExpenseCategoryErrors.NotFound;
        }

        var reminded = category.RemindFrom(command.Day, clock.Today);
        if (reminded.IsFailure)
        {
            return reminded.Error;
        }

        await db.SaveChangesAsync(cancellationToken);

        return ExpenseCategoryDetails.Of(category);
    }
}
