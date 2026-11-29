using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

/// <summary>
/// One entry in a contractor's account (ADR 0037): money he earned, or money paid to him or taken
/// off what he is owed, in Rial. The account is these entries and nothing else: the balance is
/// always added up from them, never stored or typed, so nothing can disagree with them.
/// <para>
/// <see cref="Amount"/> carries its sign: positive when the workshop owes him more, negative when
/// it owes him less. The sign comes from the <see cref="Kind"/>, never from what was typed (an
/// amount is typed as a positive number), because a sign typed by hand is the usual mistake.
/// </para>
/// <para>
/// An entry is never changed or deleted (the database refuses both). A mistake is taken back by a
/// reversal: an entry of its own, of the same contractor and kind, with the amount negated and its
/// reason, so the two add up to nothing and both stay visible. An entry is taken back once, and a
/// reversal is never taken back; the entry is made again instead. That an entry is not taken back
/// already is another row's fact, so the use case asks it before <see cref="Reverse"/>, and a
/// unique index keeps it even for two saves at the same moment.
/// </para>
/// </summary>
public sealed class LedgerEntry : Entity
{
    /// <summary>A reason is a short sentence («مبلغ را اشتباه نوشتم»), not a note, as a correction's (ADR 0035).</summary>
    public const int ReasonMaxLength = 200;

    private LedgerEntry()
    {
    }

    private LedgerEntry(Guid contractorId, LedgerEntryKind kind, Money amount, DateTimeOffset recordedAt, Guid? reversesId, string? reason)
    {
        ContractorId = contractorId;
        Kind = kind;
        Amount = amount;
        RecordedAt = recordedAt;
        ReversesId = reversesId;
        Reason = reason;
    }

    /// <summary>
    /// Whose account the entry is in. Only contractors have one today; workers (Phase 5), customers
    /// and suppliers each add their own party with their phase.
    /// </summary>
    public Guid ContractorId { get; private init; }

    public LedgerEntryKind Kind { get; private init; }

    /// <summary>Signed: positive adds to what the workshop owes him, negative takes from it.</summary>
    public Money Amount { get; private init; } = null!;

    /// <summary>When the entry was saved; no day is typed (a payment's transfer day is asked in task 2.6).</summary>
    public DateTimeOffset RecordedAt { get; private init; }

    /// <summary>The entry this one takes back, or null for an entry that is not a reversal.</summary>
    public Guid? ReversesId { get; private init; }

    /// <summary>Why the entry was taken back; exactly on a reversal.</summary>
    public string? Reason { get; private init; }

    public bool IsReversal => ReversesId is not null;

    /// <summary>
    /// A contractor's balance: his entries added up, in Rial. Positive is what the workshop owes
    /// him, negative what he owes. An entry and its reversal add up to nothing, so taking an entry
    /// back leaves the balance as it was before the entry.
    /// </summary>
    public static Money Balance(IEnumerable<LedgerEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        return entries.Aggregate(Money.Zero(Currency.Irr), (sum, entry) => sum + entry.Amount);
    }

    /// <summary>
    /// An entry in a contractor's account. <paramref name="amount"/> is how much, more than zero;
    /// the <paramref name="kind"/> gives its direction.
    /// </summary>
    public static Result<LedgerEntry> ForContractor(Guid contractorId, LedgerEntryKind kind, Money amount, DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(amount);

        if (contractorId == Guid.Empty)
        {
            throw new ArgumentException("An entry names its contractor.", nameof(contractorId));
        }

        // A contractor is paid in Rial (ADR 0002); the use case builds the amount from Rial, so
        // another currency is a bug, not a user mistake. One currency keeps his balance one sum.
        if (amount.Currency != Currency.Irr)
        {
            throw new ArgumentException("A contractor's account is in Rial (ADR 0002).", nameof(amount));
        }

        var sign = kind.Sign();

        if (!amount.IsPositive)
        {
            return LedgerErrors.AmountNotPositive;
        }

        return new LedgerEntry(contractorId, kind, sign > 0 ? amount : amount.Negate(), recordedAt, reversesId: null, reason: null);
    }

    /// <summary>
    /// Takes this entry back with <paramref name="reason"/>: a new entry of the same contractor and
    /// kind with the amount negated, to be saved beside this one, which never changes. The use
    /// case asks first that no reversal of it exists.
    /// </summary>
    public Result<LedgerEntry> Reverse(string? reason, DateTimeOffset recordedAt)
    {
        // The moment comes from the clock, which only moves forward; an earlier one is a bug, and
        // the account would read the reversal before its entry.
        if (recordedAt < RecordedAt)
        {
            throw new ArgumentOutOfRangeException(nameof(recordedAt), recordedAt, "A reversal is not recorded before the entry it takes back.");
        }

        if (IsReversal)
        {
            return LedgerErrors.EntryReversed;
        }

        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return LedgerErrors.ReasonRequired;
        }

        if (trimmed.Length > ReasonMaxLength)
        {
            return LedgerErrors.ReasonTooLong;
        }

        return new LedgerEntry(ContractorId, Kind, Amount.Negate(), recordedAt, Id, trimmed);
    }
}
