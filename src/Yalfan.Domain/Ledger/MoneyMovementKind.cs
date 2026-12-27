namespace Yalfan.Domain.Ledger;

/// <summary>
/// What a row of a money account says (task 7.1, ADR 0093). The kind gives the row's direction, so an amount is typed
/// as a positive number and its sign never by hand, as in a contractor's account (ADR 0037). A contractor's payment,
/// an expense, a sale and a cheque each bring a kind of their own with their task, so what a row is for is read from
/// the record behind it and not from a sentence.
/// </summary>
public enum MoneyMovementKind
{
    /// <summary>What was in the account when it was added to the system.</summary>
    Opening,

    /// <summary>Money that came in, typed by hand with what it was.</summary>
    In,

    /// <summary>Money that went out, typed by hand with what it was for.</summary>
    Out,

    /// <summary>One side of money moved between two of the workshop's accounts; the other side is in the other one.</summary>
    Transfer,
}
