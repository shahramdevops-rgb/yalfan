using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Ledger.ListExpenseCategories;

/// <summary>
/// Every expense category, the switched-off ones too (task 7.3, ADR 0096), in the order they were added; the panel puts
/// them in the alphabet's, as its other lists (ADR 0016), and leaves the inactive ones out of the form.
/// </summary>
public sealed record ListExpenseCategoriesQuery;

internal sealed class ListExpenseCategoriesHandler(IAppDbContext db)
    : IQueryHandler<ListExpenseCategoriesQuery, IReadOnlyList<ExpenseCategoryDetails>>
{
    public async Task<Result<IReadOnlyList<ExpenseCategoryDetails>>> Handle(
        ListExpenseCategoriesQuery query, CancellationToken cancellationToken)
    {
        var categories = await db.ExpenseCategories.AsNoTracking().OrderBy(category => category.Id).ToListAsync(cancellationToken);

        return categories.ConvertAll(ExpenseCategoryDetails.Of);
    }
}
