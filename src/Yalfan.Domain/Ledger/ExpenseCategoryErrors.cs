using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

/// <summary>The refusals of the list of expense categories (task 7.3, ADR 0096).</summary>
public static class ExpenseCategoryErrors
{
    public static readonly Error NameRequired = Error.Validation("expense_category.name_required");

    public static readonly Error NameTooLong = Error.Validation("expense_category.name_too_long");

    /// <summary>Another category, active or not, already has this name.</summary>
    public static readonly Error NameTaken = Error.Conflict("expense_category.name_taken");

    /// <summary>A reminder's day is not one a month can have (task 7.3c).</summary>
    public static readonly Error ReminderDayOutOfRange = Error.Validation("expense_category.reminder_day_out_of_range");

    /// <summary>«متفرقه» and «برداشت شخصی» are not reminded of.</summary>
    public static readonly Error NotReminded = Error.Rule("expense_category.not_reminded");

    public static readonly Error NotFound = Error.NotFound("expense_category.not_found");
}
