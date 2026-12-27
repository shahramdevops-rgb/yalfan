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
/// is where a transfer's other side is; <paramref name="Reverses"/> is the row this one takes back, and
/// <paramref name="ReversedBy"/> the one that took it back.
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
    Guid? Reverses,
    Guid? ReversedBy);

/// <summary>The account on the other side of a transfer.</summary>
public sealed record OtherMoneyAccount(Guid Id, string Name);
