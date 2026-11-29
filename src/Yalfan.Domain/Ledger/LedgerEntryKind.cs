namespace Yalfan.Domain.Ledger;

/// <summary>
/// What an entry in a contractor's account is (ADR 0037). The kind gives the entry's direction,
/// so an amount is always typed as a positive number and its sign is never typed by hand: work
/// he did is owed to him; an advance, a payment and a deduction take from what he is owed. The
/// roadmap names these four (2.5 the work, 2.6 the other three; balance = earned − advances −
/// payments); an opening balance comes with task 3.4.
/// </summary>
public enum LedgerEntryKind
{
    /// <summary>Good pieces of a work order × its copied rate (task 2.5): the workshop owes him this.</summary>
    Work,

    /// <summary>Money paid ahead of the work, at the owner's discretion (task 2.6).</summary>
    Advance,

    /// <summary>Money paid for work done, to the IBAN he gave (task 2.6).</summary>
    Payment,

    /// <summary>An amount taken off what he is owed, with its reason, such as for a piece that cannot be fixed (task 2.6).</summary>
    Deduction,
}

public static class LedgerEntryKinds
{
    /// <summary>
    /// The sign of an entry of this kind: +1 when it adds to what the workshop owes the party,
    /// −1 when it takes from it. A reversal carries the opposite sign of the entry it takes back.
    /// </summary>
    public static int Sign(this LedgerEntryKind kind) => kind switch
    {
        LedgerEntryKind.Work => 1,
        LedgerEntryKind.Advance or LedgerEntryKind.Payment or LedgerEntryKind.Deduction => -1,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a ledger entry kind."),
    };
}
