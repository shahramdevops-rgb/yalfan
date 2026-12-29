using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

/// <summary>
/// What money that went out was for (task 7.3, ADR 0096): the rent, the bills, cloth. One shared list the owner and the
/// manager keep themselves, and every «پول رفت» of the workshop's accounts names one (<see cref="MoneyMovement"/>), so a
/// month's spending is added up from the accounts' own rows and typed nowhere else.
/// <para>
/// The name is a single Persian column, as an account's is, because only the panel shows it, and it is unique, so one kind
/// of spending is not split in two. A new name is the same category's: its past rows show it too.
/// </para>
/// </summary>
public sealed class ExpenseCategory : Entity
{
    public const int NameMaxLength = 40;

    /// <summary>The longest month a reminder's day can be of. A Jalali month has 29 to 31 days.</summary>
    public const int LastReminderDay = 31;

    private ExpenseCategory()
    {
    }

    public string Name { get; private set; } = null!;

    public ExpenseCategoryKind Kind { get; private init; }

    /// <summary>
    /// An inactive category is not offered for new money; the rows that name it keep it (ADR 0022). There is no delete.
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// The day of each month from which the panel says that nothing was recorded on this category yet (task 7.3c), for what
    /// is paid every month: the rent, the wages. Null for what is not. The month is the panel's, a Jalali one (ADR 0005),
    /// and one with no such day has its last instead.
    /// </summary>
    public int? ReminderDay { get; private set; }

    /// <summary>
    /// The day the reminder began. A month before that day's is asked nothing: its rent may have been written under another
    /// category, or on paper.
    /// </summary>
    public DateOnly? RemindedSince { get; private set; }

    /// <summary>Whether money of this category says in words what it was for, its name not saying it.</summary>
    public bool NeedsReason => Kind == ExpenseCategoryKind.Other;

    /// <summary>One more kind of spending. The two of the other kinds were put in the list by the migration that made it.</summary>
    public static Result<ExpenseCategory> Create(string? name)
    {
        var category = new ExpenseCategory { Kind = ExpenseCategoryKind.Expense, IsActive = true };
        var named = category.Rename(name);

        return named.IsFailure ? named.Error : category;
    }

    public Result Rename(string? name)
    {
        var normalized = NormalizeName(name);
        if (normalized.Length == 0)
        {
            return ExpenseCategoryErrors.NameRequired;
        }

        if (normalized.Length > NameMaxLength)
        {
            return ExpenseCategoryErrors.NameTooLong;
        }

        Name = normalized;
        return Result.Success();
    }

    /// <summary>
    /// Says from which day of each month its expense is reminded of, or takes the reminder off with null. Another day is the
    /// same reminder put right, so it does not begin again.
    /// </summary>
    public Result RemindFrom(int? day, DateOnly today)
    {
        if (day is null)
        {
            ReminderDay = null;
            RemindedSince = null;
            return Result.Success();
        }

        // «متفرقه» is no one thing that comes every month, and what the owner takes is no expense.
        if (Kind != ExpenseCategoryKind.Expense)
        {
            return ExpenseCategoryErrors.NotReminded;
        }

        if (day is < 1 or > LastReminderDay)
        {
            return ExpenseCategoryErrors.ReminderDayOutOfRange;
        }

        ReminderDay = day;
        RemindedSince ??= today;
        return Result.Success();
    }

    /// <summary>A name as it is stored and compared, its digits in Persian, as an account's.</summary>
    public static string NormalizeName(string? name) => Digits.ToPersian(PersianText.Normalize(name));

    public void Deactivate() => IsActive = false;

    /// <summary>Back in use, and reminded of again from today: nothing was to be recorded while it was off.</summary>
    public void Activate(DateOnly today)
    {
        if (!IsActive && ReminderDay is not null)
        {
            RemindedSince = today;
        }

        IsActive = true;
    }
}
