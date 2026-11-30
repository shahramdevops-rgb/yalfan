using FluentValidation;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>The checks of an entry typed in the account that need no database, shared by its use cases.</summary>
internal static class LedgerRules
{
    /// <summary>
    /// The account's revision the page was showing: the number of its last typed entry, 0 before
    /// the first (ADR 0039). Sent with every entry typed in the account.
    /// </summary>
    public static void AccountRevision<T>(this IRuleBuilder<T, int?> rule) => rule.NotNull().GreaterThanOrEqualTo(0);

    /// <summary>
    /// An amount in Rial, typed positive: the kind gives its direction (ADR 0037), and at most 15
    /// digits, the panel's field (ADR 0024). Refused with the ledger's own codes on the field, so the
    /// form points at the amount.
    /// </summary>
    public static void Amount<T>(this IRuleBuilder<T, long?> rule) =>
        rule.NotNull()
            .GreaterThan(0).WithErrorCode(LedgerErrors.AmountNotPositive.Code)
            .LessThanOrEqualTo(LedgerEntry.MaxTypedAmount).WithErrorCode(LedgerErrors.AmountTooLarge.Code);

    /// <summary>A reason, said and short (ADR 0037): why a deduction, or why an entry is taken back.</summary>
    public static void Reason<T>(this IRuleBuilder<T, string?> rule) =>
        rule.NotEmpty().MaximumLength(LedgerEntry.ReasonMaxLength);
}
