using Yalfan.Domain.Ledger;

namespace Yalfan.Domain.Tests.Ledger;

/// <summary>What money that went out was for (task 7.3, ADR 0096).</summary>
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
}
