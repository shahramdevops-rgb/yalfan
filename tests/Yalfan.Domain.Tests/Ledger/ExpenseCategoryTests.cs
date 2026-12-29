using Yalfan.Domain.Ledger;

namespace Yalfan.Domain.Tests.Ledger;

/// <summary>What money that went out was for (task 7.3, ADR 0096), and the reminder of what comes every month (7.3c).</summary>
public class ExpenseCategoryTests
{
    [Fact]
    public void A_category_added_by_hand_is_an_expense_and_its_name_is_tidied()
    {
        var category = ExpenseCategory.Create("  چاي   و قند 2 ").Value;

        Assert.Equal(("چای و قند ۲", ExpenseCategoryKind.Expense, true), (category.Name, category.Kind, category.IsActive));
        Assert.False(category.NeedsReason);
    }

    [Fact]
    public void A_category_has_a_name_and_a_short_one()
    {
        var category = ExpenseCategory.Create("اجاره").Value;
        var tooLong = new string('ا', ExpenseCategory.NameMaxLength + 1);

        Assert.Equal(ExpenseCategoryErrors.NameRequired, ExpenseCategory.Create(" ").Error);
        Assert.Equal(ExpenseCategoryErrors.NameTooLong, ExpenseCategory.Create(tooLong).Error);
        Assert.Equal(ExpenseCategoryErrors.NameRequired, category.Rename(null).Error);
        Assert.Equal(ExpenseCategoryErrors.NameTooLong, category.Rename(tooLong).Error);
        Assert.Equal("اجاره", category.Name);
    }

    [Fact]
    public void A_reminder_is_from_a_day_a_month_has_and_begins_the_day_it_is_written()
    {
        var category = ExpenseCategory.Create("اجاره").Value;
        var written = new DateOnly(2026, 12, 29);
        Assert.Equal((null, null), (category.ReminderDay, category.RemindedSince));

        foreach (var wrong in new[] { -1, 0, 32 })
        {
            Assert.Equal(ExpenseCategoryErrors.ReminderDayOutOfRange, category.RemindFrom(wrong, written).Error);
        }

        Assert.Equal((null, null), (category.ReminderDay, category.RemindedSince));
        Assert.True(category.RemindFrom(1, written).IsSuccess);

        // Another day is the same reminder put right; one taken off and written again is a new one.
        Assert.True(category.RemindFrom(31, written.AddDays(40)).IsSuccess);
        Assert.Equal((31, written), (category.ReminderDay, category.RemindedSince));
        Assert.True(category.RemindFrom(null, written.AddDays(50)).IsSuccess);
        Assert.Equal((null, null), (category.ReminderDay, category.RemindedSince));
        Assert.True(category.RemindFrom(5, written.AddDays(60)).IsSuccess);
        Assert.Equal((5, written.AddDays(60)), (category.ReminderDay, category.RemindedSince));
    }

    [Fact]
    public void A_category_back_in_use_is_reminded_of_from_that_day()
    {
        var written = new DateOnly(2026, 12, 29);
        var category = ExpenseCategory.Create("اجاره").Value;
        Assert.True(category.RemindFrom(5, written).IsSuccess);

        // Switched on when it already was: nothing began.
        category.Activate(written.AddDays(1));
        Assert.Equal((5, written), (category.ReminderDay, category.RemindedSince));

        category.Deactivate();
        Assert.Equal((5, written), (category.ReminderDay, category.RemindedSince));
        category.Activate(written.AddDays(90));
        Assert.Equal((true, 5, written.AddDays(90)), (category.IsActive, category.ReminderDay, category.RemindedSince));

        // One that is not reminded of does not become so.
        var other = ExpenseCategory.Create("تعمیر چرخ").Value;
        other.Deactivate();
        other.Activate(written);
        Assert.Null(other.RemindedSince);
    }
}
