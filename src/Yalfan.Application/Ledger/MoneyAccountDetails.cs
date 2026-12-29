using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>
/// One of the workshop's own accounts with what is in it, in Rial (task 7.1, ADR 0093). <paramref name="Balance"/> is its
/// rows added up, below zero when money went out that was never written as coming in. <paramref name="OpeningBalance"/>
/// is what was in it on <paramref name="OpenedOn"/>, 0 when it was empty or its opening was taken back, and then one can be
/// written. <paramref name="Revision"/> is the number of its last row, or of the one just written in the answer to a write.
/// </summary>
public sealed record MoneyAccountDetails(
    Guid Id,
    string Name,
    MoneyAccountKind Kind,
    bool IsActive,
    DateOnly OpenedOn,
    long OpeningBalance,
    long Balance,
    int Revision);

/// <summary>
/// One row of an account. <paramref name="Number"/> is its number in the account; a page sends back that of the last row it
/// shows, as the revision it saw. <paramref name="Amount"/> is signed, positive when money came in. <paramref name="OtherAccount"/>
/// is where a transfer's other side is, and <paramref name="Payment"/> whom a payment went to, on the row that takes one back
/// too; <paramref name="ExpenseCategory"/> is what money that went out was for, on that one too, and null on what was typed
/// before the categories were there; <paramref name="Reverses"/> is the row this one takes back, and <paramref name="ReversedBy"/> the one that took it back.
/// </summary>
public sealed record MoneyMovementDetails(
    Guid Id,
    int Number,
    MoneyMovementKind Kind,
    long Amount,
    DateOnly OccurredOn,
    DateTimeOffset RecordedAt,
    string? Reason,
    OtherMoneyAccount? OtherAccount,
    MovementPayment? Payment,
    MovementCategory? ExpenseCategory,
    Guid? Reverses,
    Guid? ReversedBy);

/// <summary>The account on the other side of a transfer.</summary>
public sealed record OtherMoneyAccount(Guid Id, string Name);

/// <summary>The expense category of money that went out (task 7.3), by its name now.</summary>
public sealed record MovementCategory(Guid Id, string Name);

/// <summary>
/// The contractor a payment went to (task 7.1c), whether it was an advance or a payment in their account, and the bank's
/// tracking number when it was typed, which finds the row in the bank's own list.
/// </summary>
public sealed record MovementPayment(Guid ContractorId, string FullName, LedgerEntryKind Kind, string? BankReference);
