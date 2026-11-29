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
/// <para>
/// A <see cref="LedgerEntryKind.Work"/> entry is a pay line (task 2.5, ADR 0038): it names the
/// delivery row it pays (<see cref="WorkOrderDeliveryId"/>), one entry per row, and is never typed
/// in the account. A check credits its good pieces × the work order's copied rate; the reversal of
/// a wrong check takes that entry back, naming the reversal's own row. So every Rial earned leads
/// to a checked delivery, and a work entry is taken back only by its delivery's correction.
/// </para>
/// </summary>
public sealed class LedgerEntry : Entity
{
    /// <summary>A reason is a short sentence («مبلغ را اشتباه نوشتم»), not a note, as a correction's (ADR 0035).</summary>
    public const int ReasonMaxLength = 200;

    private LedgerEntry()
    {
    }

    private LedgerEntry(
        Guid contractorId,
        LedgerEntryKind kind,
        Money amount,
        DateTimeOffset recordedAt,
        Guid? reversesId,
        string? reason,
        Guid? workOrderDeliveryId)
    {
        ContractorId = contractorId;
        Kind = kind;
        Amount = amount;
        RecordedAt = recordedAt;
        ReversesId = reversesId;
        Reason = reason;
        WorkOrderDeliveryId = workOrderDeliveryId;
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

    /// <summary>
    /// The delivery row a work entry pays (ADR 0038): a check, or the reversal of a wrong check.
    /// Set exactly on a <see cref="LedgerEntryKind.Work"/> entry; one entry per row.
    /// </summary>
    public Guid? WorkOrderDeliveryId { get; private init; }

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
    /// An entry typed in a contractor's account: an advance, a payment or a deduction (task 2.6).
    /// <paramref name="amount"/> is how much, more than zero; the <paramref name="kind"/> gives its
    /// direction. A work entry is never typed: it is posted for its delivery (<see cref="ForWork"/>).
    /// </summary>
    public static Result<LedgerEntry> ForContractor(Guid contractorId, LedgerEntryKind kind, Money amount, DateTimeOffset recordedAt)
    {
        EnsureContractorAmount(contractorId, amount);

        var sign = kind.Sign();
        if (kind == LedgerEntryKind.Work)
        {
            throw new ArgumentException("A work entry names the delivery it pays (ForWork).", nameof(kind));
        }

        if (!amount.IsPositive)
        {
            return LedgerErrors.AmountNotPositive;
        }

        return new LedgerEntry(contractorId, kind, sign > 0 ? amount : amount.Negate(), recordedAt, reversesId: null, reason: null, workOrderDeliveryId: null);
    }

    /// <summary>
    /// A pay line (task 2.5, ADR 0038): what the check <paramref name="workOrderDeliveryId"/> is
    /// worth, its good pieces × the work order's copied rate, credited to the contractor at the
    /// moment the check is saved, in the same save. The amount is worked out by the work order,
    /// never typed, and a check of no good piece posts nothing, so an amount of zero or less is a bug.
    /// </summary>
    public static LedgerEntry ForWork(Guid contractorId, Guid workOrderDeliveryId, Money amount, DateTimeOffset recordedAt)
    {
        EnsureContractorAmount(contractorId, amount);

        if (workOrderDeliveryId == Guid.Empty)
        {
            throw new ArgumentException("A work entry names the delivery it pays.", nameof(workOrderDeliveryId));
        }

        if (!amount.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "A check of no good piece posts nothing.");
        }

        return new LedgerEntry(contractorId, LedgerEntryKind.Work, amount, recordedAt, reversesId: null, reason: null, workOrderDeliveryId);
    }

    /// <summary>
    /// Takes this entry back with <paramref name="reason"/>: a new entry of the same contractor and
    /// kind with the amount negated, to be saved beside this one, which never changes. The use
    /// case asks first that no reversal of it exists. A work entry is taken back only by its
    /// delivery's correction, and its reversal names the correction's reversal row
    /// (<paramref name="workOrderDeliveryId"/>, ADR 0038); an entry of another kind names none.
    /// </summary>
    public Result<LedgerEntry> Reverse(string? reason, DateTimeOffset recordedAt, Guid? workOrderDeliveryId = null)
    {
        // The moment comes from the clock, which only moves forward; an earlier one is a bug, and
        // the account would read the reversal before its entry.
        if (recordedAt < RecordedAt)
        {
            throw new ArgumentOutOfRangeException(nameof(recordedAt), recordedAt, "A reversal is not recorded before the entry it takes back.");
        }

        // Taking a work entry back while its check stands, or naming a row on a typed entry, would
        // leave the account and the deliveries disagreeing; either is a bug in the use case.
        if ((Kind == LedgerEntryKind.Work) != (workOrderDeliveryId is not null) || workOrderDeliveryId == Guid.Empty)
        {
            throw new ArgumentException(
                "A work entry is taken back by its delivery's reversal row, and only a work entry names one.", nameof(workOrderDeliveryId));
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

        return new LedgerEntry(ContractorId, Kind, Amount.Negate(), recordedAt, Id, trimmed, workOrderDeliveryId);
    }

    /// <summary>
    /// Every entry names its contractor, in Rial (ADR 0002): the use case builds the amount from
    /// Rial, so another currency is a bug, not a user mistake. One currency keeps his balance one sum.
    /// </summary>
    private static void EnsureContractorAmount(Guid contractorId, Money amount)
    {
        ArgumentNullException.ThrowIfNull(amount);

        if (contractorId == Guid.Empty)
        {
            throw new ArgumentException("An entry names its contractor.", nameof(contractorId));
        }

        if (amount.Currency != Currency.Irr)
        {
            throw new ArgumentException("A contractor's account is in Rial (ADR 0002).", nameof(amount));
        }
    }
}
