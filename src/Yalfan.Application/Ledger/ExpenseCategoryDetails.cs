using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>
/// A category of the list (task 7.3, ADR 0096). <paramref name="Kind"/> tells the two the page says something about: the one
/// whose money always says what it was for, and the one that is no expense of the workshop. With
/// <paramref name="ReminderDay"/> it is paid every month, and the page says so of a month from the one of
/// <paramref name="RemindedSince"/> on that has nothing of it by that day (task 7.3c): which days a month has is the page's
/// own calendar, so the page is the one that looks (ADR 0005).
/// </summary>
public sealed record ExpenseCategoryDetails(
    Guid Id, string Name, ExpenseCategoryKind Kind, bool IsActive, int? ReminderDay, DateOnly? RemindedSince)
{
    internal static ExpenseCategoryDetails Of(ExpenseCategory category) =>
        new(category.Id, category.Name, category.Kind, category.IsActive, category.ReminderDay, category.RemindedSince);
}

internal static class ExpenseCategoryNames
{
    /// <summary>
    /// Whether another category has the name, for a coded answer; the unique index stops one that slips past at the same
    /// moment.
    /// </summary>
    public static Task<bool> TakenAsync(IAppDbContext db, ExpenseCategory category, CancellationToken cancellationToken) =>
        db.ExpenseCategories.AnyAsync(other => other.Name == category.Name && other.Id != category.Id, cancellationToken);
}
