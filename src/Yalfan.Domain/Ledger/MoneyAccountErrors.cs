using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

/// <summary>
/// The refusals of the workshop's own accounts (task 7.1, ADR 0093). An amount and a reason are refused with the codes of
/// a contractor's account (<see cref="LedgerErrors"/>), because they are the same fields with the same rules.
/// </summary>
public static class MoneyAccountErrors
{
    public static readonly Error NameRequired = Error.Validation("money_account.name_required");

    public static readonly Error NameTooLong = Error.Validation("money_account.name_too_long");

    /// <summary>Another account, active or not, already has this name.</summary>
    public static readonly Error NameTaken = Error.Conflict("money_account.name_taken");

    public static readonly Error NotFound = Error.NotFound("money_account.not_found");

    /// <summary>
    /// Another row was written in the account since the page was loaded (Q.13), or in the other account of a transfer at
    /// this same moment. The page loads the account again.
    /// </summary>
    public static readonly Error Changed = Error.Conflict("money_account.changed");

    /// <summary>An account has one opening balance at a time; a wrong one is taken back first.</summary>
    public static readonly Error OpeningExists = Error.Conflict("money_account.opening_exists");

    public static readonly Error OccurredOnFuture = Error.Validation("money_account.occurred_on_future");

    /// <summary>More than <see cref="MoneyMovement.OccurredMaxDaysBack"/> days ago: a mistyped year.</summary>
    public static readonly Error OccurredOnTooOld = Error.Validation("money_account.occurred_on_too_old");

    /// <summary>Before the day the account was added: it is in the opening balance already and would be counted twice.</summary>
    public static readonly Error OccurredBeforeOpening = Error.Validation("money_account.occurred_before_opening");

    /// <summary>The account money is moved to is not there.</summary>
    public static readonly Error OtherAccountNotFound = Error.NotFound("money_account.other_account_not_found");

    /// <summary>Money moved from an account to itself.</summary>
    public static readonly Error SameAccount = Error.Validation("money_account.same_account");

    /// <summary>The row to take back is not in this account.</summary>
    public static readonly Error MovementNotFound = Error.NotFound("money_account.movement_not_found");

    /// <summary>The row is taken back already, or itself takes one back; it is made again instead.</summary>
    public static readonly Error MovementReversed = Error.Conflict("money_account.movement_reversed");

    /// <summary>
    /// A contractor's payment is taken back in the contractor's account, which takes its row here back with it (task 7.1c).
    /// Taken back from here alone, the two accounts would disagree.
    /// </summary>
    public static readonly Error PaymentNotReversible = Error.Rule("money_account.payment_not_reversible");
}
