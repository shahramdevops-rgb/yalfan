using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

public static class LedgerErrors
{
    /// <summary>The contractor whose account is asked for does not exist.</summary>
    public static readonly Error ContractorNotFound = Error.NotFound("ledger.contractor_not_found");

    /// <summary>
    /// An amount is more than zero: the kind gives its direction (ADR 0037), so a minus sign is
    /// never typed, and an entry of nothing means nothing.
    /// </summary>
    public static readonly Error AmountNotPositive = Error.Validation("ledger.amount_not_positive");

    /// <summary>
    /// A typed amount has at most 15 digits, as the panel's Rial field (ADR 0024): more is a mistake
    /// at the keyboard, and amounts near <c>long</c>'s end would make the account's sum overflow, so
    /// that account could never be read again (found by the review of 2.6, ADR 0039).
    /// </summary>
    public static readonly Error AmountTooLarge = Error.Validation("ledger.amount_too_large");

    /// <summary>The entry to take back is not in this account.</summary>
    public static readonly Error EntryNotFound = Error.NotFound("ledger.entry_not_found");

    /// <summary>
    /// The entry is taken back already, or is itself a reversal: an entry is taken back once, and
    /// a reversal is never taken back; the entry is made again instead.
    /// </summary>
    public static readonly Error EntryReversed = Error.Conflict("ledger.entry_reversed");

    /// <summary>A reversal says why: a reversal with no reason means nothing later.</summary>
    public static readonly Error ReasonRequired = Error.Validation("ledger.reason_required");

    public static readonly Error ReasonTooLong = Error.Validation("ledger.reason_too_long");

    /// <summary>
    /// Another entry was typed in the account since the page was loaded (Q.13, ADR 0039): a
    /// record holding money refuses a save from a stale page, so a payment typed from two open
    /// pages is saved once. The page loads the account again. A settlement answers it too when a
    /// work order it names changed since the page showed it (ADR 0040).
    /// </summary>
    public static readonly Error AccountChanged = Error.Conflict("ledger.account_changed");

    /// <summary>
    /// An advance or a payment for a contractor with no IBAN: every one goes to the IBAN he gave
    /// (decided 1405/09/06), so it waits until his IBAN is on his profile. A deduction moves no
    /// money and needs none.
    /// </summary>
    public static readonly Error IbanNotSet = Error.Rule("ledger.iban_not_set");

    /// <summary>
    /// The workshop's account an advance or a payment is said to have left is not there, or is the
    /// cash, from which nobody is paid (task 7.1c, ADR 0093).
    /// </summary>
    public static readonly Error PaymentAccountNotFound = Error.NotFound("ledger.payment_account_not_found");

    /// <summary>
    /// A work entry is taken back only by its delivery's correction (ADR 0038), never from the
    /// account, or the account and the deliveries would disagree.
    /// </summary>
    public static readonly Error WorkEntryNotReversible = Error.Rule("ledger.work_entry_not_reversible");

    /// <summary>The day of a transfer is today or before: money not sent yet is not recorded.</summary>
    public static readonly Error PaidOnFuture = Error.Validation("ledger.paid_on_future");

    /// <summary>The day of a transfer is within the last month; earlier is most likely a mistyped year.</summary>
    public static readonly Error PaidOnTooOld = Error.Validation("ledger.paid_on_too_old");

    public static readonly Error BankReferenceTooLong = Error.Validation("ledger.bank_reference_too_long");

    /// <summary>A settlement names each of its work orders once (ADR 0040); twice is a mistake in the page.</summary>
    public static readonly Error WorkOrderDuplicate = Error.Validation("ledger.work_order_duplicate");
}
