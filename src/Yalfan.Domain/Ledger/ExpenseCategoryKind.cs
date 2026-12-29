namespace Yalfan.Domain.Ledger;

/// <summary>
/// How an expense category is counted (task 7.3, ADR 0096). It never changes: a change would move money of past months
/// from one side to the other. The two that are not <see cref="Expense"/> are in the list from the start, one of each.
/// </summary>
public enum ExpenseCategoryKind
{
    /// <summary>What the workshop spends: the rent, the bills, cloth. Every category added by hand is this.</summary>
    Expense,

    /// <summary>
    /// «متفرقه»: spent by the workshop too, on what has no category. Its name says nothing, so what it was for is always
    /// asked.
    /// </summary>
    Other,

    /// <summary>
    /// «برداشت شخصی»: what the owner takes for personal use. It leaves the account and is no expense of the workshop, which
    /// would otherwise look dearer to run than it is.
    /// </summary>
    Personal,
}
