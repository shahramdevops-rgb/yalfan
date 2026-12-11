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
/// already is another row's fact, so the use case asks it before reversing, and a unique index
/// keeps it even for two saves at the same moment.
/// </para>
/// <para>
/// A <see cref="LedgerEntryKind.Work"/> entry is a pay line (task 2.5, ADR 0038): it names the
/// delivery row it pays (<see cref="WorkOrderDeliveryId"/>), one entry per row, and is never typed
/// in the account. A check credits its good pieces × the work order's copied rate; the reversal of
/// a wrong check takes that entry back, naming the reversal's own row. So every Rial earned leads
/// to a checked delivery, and a work entry is taken back only by its delivery's correction.
/// </para>
/// <para>
/// Every other entry is typed in the account (task 2.6, ADR 0039): an advance or a payment names
/// the bank transfer it records (<see cref="BankTransferId"/>), a deduction says why
/// (<see cref="Reason"/>), and each, with the reversals of such entries, takes the next number of
/// the account's typed entries (<see cref="TypedNumber"/>). The last number is the account's
/// revision: a page that saw another one is stale, and a unique index keeps two saves at the same
/// moment from both taking the same number.
/// </para>
/// <para>
/// A <see cref="LedgerEntryKind.Credit"/> (task 2.7b, ADR 0041) is typed too: it adds to what he is
/// owed for the work order it names (<see cref="WorkOrderId"/>), which paid him too little, and
/// says why. Work is still never typed: the credit fixes a work order's pay, such as a wrong rate,
/// which no correction can, since the rate copied onto it never changes.
/// </para>
/// </summary>
public sealed class LedgerEntry : Entity
{
    /// <summary>A reason is a short sentence («مبلغ را اشتباه نوشتم»), not a note, as a correction's (ADR 0035).</summary>
    public const int ReasonMaxLength = 200;

    /// <summary>
    /// The largest amount typed in the account: 15 digits, the panel's Rial field (ADR 0024). The
    /// database repeats it, so no typed entry can bring an account's sum near <c>long</c>'s end.
    /// </summary>
    public const long MaxTypedAmount = 999_999_999_999_999;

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
        Guid? workOrderDeliveryId,
        int? typedNumber,
        Guid? bankTransferId,
        Guid? workOrderId)
    {
        ContractorId = contractorId;
        Kind = kind;
        Amount = amount;
        RecordedAt = recordedAt;
        ReversesId = reversesId;
        Reason = reason;
        WorkOrderDeliveryId = workOrderDeliveryId;
        TypedNumber = typedNumber;
        BankTransferId = bankTransferId;
        WorkOrderId = workOrderId;
    }

    /// <summary>
    /// Whose account the entry is in. Only contractors have one today; workers (Phase 5), customers
    /// and suppliers each add their own party with their phase.
    /// </summary>
    public Guid ContractorId { get; private init; }

    public LedgerEntryKind Kind { get; private init; }

    /// <summary>Signed: positive adds to what the workshop owes him, negative takes from it.</summary>
    public Money Amount { get; private init; } = null!;

    /// <summary>When the entry was saved; the day a transfer was sent is on the transfer (ADR 0039).</summary>
    public DateTimeOffset RecordedAt { get; private init; }

    /// <summary>The entry this one takes back, or null for an entry that is not a reversal.</summary>
    public Guid? ReversesId { get; private init; }

    /// <summary>
    /// Why: on a reversal, why the entry was taken back; on a deduction or a credit, what it is for
    /// («۲ تکه‌ی خراب برگهٔ کار ۱۹», «نرخ ۱۲۰٬۰۰۰ بود نه ۱۰۰٬۰۰۰»). Set exactly on those three.
    /// </summary>
    public string? Reason { get; private init; }

    /// <summary>
    /// The delivery row a work entry pays (ADR 0038): a check, or the reversal of a wrong check.
    /// Set exactly on a <see cref="LedgerEntryKind.Work"/> entry; one entry per row.
    /// </summary>
    public Guid? WorkOrderDeliveryId { get; private init; }

    /// <summary>
    /// The entry's number among those typed in the account, 1, 2, 3… with no gap (ADR 0039): set
    /// exactly on an entry that is not work, reversals of such entries included. The last one is
    /// the account's revision; work is not numbered, because a check does not make a payment typed
    /// on an open page wrong.
    /// </summary>
    public int? TypedNumber { get; private init; }

    /// <summary>The transfer an advance or a payment records (ADR 0039); set exactly on those that are not reversals.</summary>
    public Guid? BankTransferId { get; private init; }

    /// <summary>
    /// The work order a credit makes right (ADR 0041), his own; set exactly on a credit that is not
    /// a reversal. Its reversal names none, as a payment's names no transfer: the entry it takes
    /// back does.
    /// </summary>
    public Guid? WorkOrderId { get; private init; }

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
    /// An advance or a payment (task 2.6): <paramref name="amount"/>, more than zero, sent to him by
    /// <paramref name="transfer"/>, as the account's typed entry <paramref name="typedNumber"/>.
    /// An advance larger than the work checked leaves the rest as his debt (1405/09/06), so nothing
    /// here is measured against the balance.
    /// </summary>
    public static Result<LedgerEntry> ForTransfer(
        Guid contractorId, LedgerEntryKind kind, Money amount, BankTransfer transfer, int typedNumber, DateTimeOffset recordedAt)
    {
        EnsureContractorAmount(contractorId, amount);
        ArgumentNullException.ThrowIfNull(transfer);
        EnsureTypedNumber(typedNumber);

        if (kind is not (LedgerEntryKind.Advance or LedgerEntryKind.Payment))
        {
            throw new ArgumentException("Only an advance or a payment is sent by a transfer.", nameof(kind));
        }

        var checkedAmount = CheckTypedAmount(amount);
        if (checkedAmount.IsFailure)
        {
            return checkedAmount.Error;
        }

        return new LedgerEntry(
            contractorId, kind, amount.Negate(), recordedAt, reversesId: null, reason: null, workOrderDeliveryId: null, typedNumber, transfer.Id, workOrderId: null);
    }

    /// <summary>
    /// A deduction (task 2.6): <paramref name="amount"/>, more than zero, taken off what he is owed
    /// for <paramref name="reason"/>, such as a piece that cannot be fixed (decided 1405/09/08), as
    /// the account's typed entry <paramref name="typedNumber"/>. It moves no money, so it needs no
    /// transfer and no IBAN.
    /// </summary>
    public static Result<LedgerEntry> ForDeduction(
        Guid contractorId, Money amount, string? reason, int typedNumber, DateTimeOffset recordedAt)
    {
        EnsureContractorAmount(contractorId, amount);
        EnsureTypedNumber(typedNumber);

        var checkedAmount = CheckTypedAmount(amount);
        if (checkedAmount.IsFailure)
        {
            return checkedAmount.Error;
        }

        var why = CheckReason(reason);
        if (why.IsFailure)
        {
            return why.Error;
        }

        return new LedgerEntry(
            contractorId, LedgerEntryKind.Deduction, amount.Negate(), recordedAt, reversesId: null, why.Value, workOrderDeliveryId: null, typedNumber, bankTransferId: null, workOrderId: null);
    }

    /// <summary>
    /// A credit (task 2.7b, ADR 0041): <paramref name="amount"/>, more than zero, added to what he is
    /// owed for his work order <paramref name="workOrderId"/>, which paid him too little, for
    /// <paramref name="reason"/>, as the account's typed entry <paramref name="typedNumber"/>. The
    /// use case asks first that the work order is his, not cancelled, and had a piece back. It
    /// moves no money: what he is owed is paid by a payment, as ever.
    /// </summary>
    public static Result<LedgerEntry> ForCredit(
        Guid contractorId, Guid workOrderId, Money amount, string? reason, int typedNumber, DateTimeOffset recordedAt)
    {
        EnsureContractorAmount(contractorId, amount);
        EnsureTypedNumber(typedNumber);

        if (workOrderId == Guid.Empty)
        {
            throw new ArgumentException("A credit names the work order it makes right.", nameof(workOrderId));
        }

        var checkedAmount = CheckTypedAmount(amount);
        if (checkedAmount.IsFailure)
        {
            return checkedAmount.Error;
        }

        var why = CheckReason(reason);
        if (why.IsFailure)
        {
            return why.Error;
        }

        return new LedgerEntry(
            contractorId, LedgerEntryKind.Credit, amount, recordedAt, reversesId: null, why.Value, workOrderDeliveryId: null, typedNumber, bankTransferId: null, workOrderId);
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

        return new LedgerEntry(
            contractorId, LedgerEntryKind.Work, amount, recordedAt, reversesId: null, reason: null, workOrderDeliveryId, typedNumber: null, bankTransferId: null, workOrderId: null);
    }

    /// <summary>
    /// Takes this typed entry back with <paramref name="reason"/>, from the account (task 2.6; a
    /// credit too, task 2.7b): a new entry of the same contractor and kind with the amount negated,
    /// as the account's typed entry <paramref name="typedNumber"/>, to be saved beside this one,
    /// which never changes. The use case asks first that no reversal of it exists, and answers a
    /// work entry with a code of its own: a work entry is taken back only by its delivery's
    /// correction (<see cref="ReverseWork"/>).
    /// </summary>
    public Result<LedgerEntry> ReverseTyped(string? reason, int typedNumber, DateTimeOffset recordedAt)
    {
        if (Kind == LedgerEntryKind.Work)
        {
            throw new InvalidOperationException("A work entry is taken back by its delivery's correction (ReverseWork).");
        }

        EnsureTypedNumber(typedNumber);

        return Reverse(reason, recordedAt, workOrderDeliveryId: null, typedNumber);
    }

    /// <summary>
    /// Takes this work entry back with the correction's <paramref name="reason"/> (ADR 0038): its
    /// reversal names the correction's reversal row <paramref name="reversalRowId"/>, so the account
    /// and the deliveries never disagree. Only a work entry is taken back this way.
    /// </summary>
    public Result<LedgerEntry> ReverseWork(string? reason, Guid reversalRowId, DateTimeOffset recordedAt)
    {
        // Naming a row on a typed entry would tie it to a delivery it never paid; a bug in the use case.
        if (Kind != LedgerEntryKind.Work)
        {
            throw new InvalidOperationException("Only a work entry is taken back by a delivery's correction.");
        }

        if (reversalRowId == Guid.Empty)
        {
            throw new ArgumentException("A work entry is taken back by its delivery's reversal row.", nameof(reversalRowId));
        }

        return Reverse(reason, recordedAt, reversalRowId, typedNumber: null);
    }

    private Result<LedgerEntry> Reverse(string? reason, DateTimeOffset recordedAt, Guid? workOrderDeliveryId, int? typedNumber)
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

        var why = CheckReason(reason);
        if (why.IsFailure)
        {
            return why.Error;
        }

        // The transfer stays the advance's or the payment's: the reversal records no money sent;
        // and the work order stays the credit's, as the entry taken back names it.
        return new LedgerEntry(
            ContractorId, Kind, Amount.Negate(), recordedAt, Id, why.Value, workOrderDeliveryId, typedNumber, bankTransferId: null, workOrderId: null);
    }

    /// <summary>A typed amount is more than zero (the kind gives its direction) and at most 15 digits.</summary>
    private static Result CheckTypedAmount(Money amount)
    {
        if (!amount.IsPositive)
        {
            return LedgerErrors.AmountNotPositive;
        }

        return amount.Amount > MaxTypedAmount ? LedgerErrors.AmountTooLarge : Result.Success();
    }

    /// <summary>A reason is said, and short; surrounding spaces are not part of it.</summary>
    private static Result<string> CheckReason(string? reason)
    {
        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return LedgerErrors.ReasonRequired;
        }

        if (trimmed.Length > ReasonMaxLength)
        {
            return LedgerErrors.ReasonTooLong;
        }

        return trimmed;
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

    /// <summary>The use case gives the number after the last one the page saw; the first is 1.</summary>
    private static void EnsureTypedNumber(int typedNumber)
    {
        if (typedNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(typedNumber), typedNumber, "A typed entry's number starts at 1.");
        }
    }
}
