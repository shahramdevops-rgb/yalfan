using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.SetExpenseCategoryActive;

/// <summary>
/// Switches a category off, so it is not offered for new money, or on again (ADR 0022). The rows that name it keep it, and
/// what was spent on it is still counted. Any of them can be, the two of the other kinds too.
/// </summary>
public sealed record SetExpenseCategoryActiveCommand(Guid Id, bool IsActive);

internal sealed class SetExpenseCategoryActiveHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<SetExpenseCategoryActiveCommand, ExpenseCategoryDetails>
{
    public async Task<Result<ExpenseCategoryDetails>> Handle(SetExpenseCategoryActiveCommand command, CancellationToken cancellationToken)
    {
        var category = await db.ExpenseCategories.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (category is null)
        {
            return ExpenseCategoryErrors.NotFound;
        }

        if (command.IsActive)
        {
            category.Activate(clock.Today);
        }
        else
        {
            category.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);

        return ExpenseCategoryDetails.Of(category);
    }
}
