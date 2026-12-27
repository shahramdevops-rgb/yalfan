using FluentValidation;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>
/// The checks of a money account's own fields, for the form that adds one and for its page. Its amounts, reasons and
/// revision are checked as a contractor's account checks them (<see cref="LedgerRules"/>).
/// </summary>
internal static class MoneyAccountRules
{
    public static void MoneyAccountName<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.NotEmpty().MaximumLength(MoneyAccount.NameMaxLength);

    public static void MoneyAccountKind<T>(this IRuleBuilderInitial<T, MoneyAccountKind?> rule) => rule.NotNull().IsInEnum();
}
