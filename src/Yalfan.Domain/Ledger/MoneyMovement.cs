using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

/// <summary>
/// One row of a money account (task 7.1, ADR 0093): so much came into it or went out of it, in Rial. What is in the
/// account is its rows added up.
/// <para>
/// <see cref="Amount"/> carries its sign, positive when it came in. The sign comes from what the row is, never from what
/// was typed, as in a contractor's account (ADR 0037).
/// </para>
/// <para>
/// A row is never changed or deleted (the database refuses both). A mistake is taken back by a row of its own, of the
/// same account, kind and day, with the amount negated and with why, so the two add up to nothing and both stay to be
/// read. A row is taken back once, and one that takes another back never is; the row is made again instead.
/// </para>
/// <para>
/// Money moved between two accounts is two rows, one in each, written and taken back together, so what the workshop has
/// in all never changes by it.
/// </para>
/// <para>
/// A contractor's advance or payment is a row too (task 7.1c), saved with its entry in the contractor's account and taken
/// back with it, never here alone.
/// </para>
/// <para>
/// Money that went out names what it was for, one of the workshop's expense categories (task 7.3, ADR 0096), and so does
/// the row that takes it back, so the rows of a category add up to what was spent on it.
/// </para>
/// </summary>
public sealed class MoneyMovement : Entity
{
    /// <summary>What it was for, or why it was taken back: a short sentence, as in a contractor's account.</summary>
    public const int ReasonMaxLength = LedgerEntry.ReasonMaxLength;

    /// <summary>15 digits, the panel's Rial field, so no account's sum comes near the end of a <c>long</c> (ADR 0039).</summary>
    public const long MaxAmount = LedgerEntry.MaxTypedAmount;

    /// <summary>How far back a row's day may be, as a payment's (ADR 0039): it catches a mistyped year.</summary>
    public const int OccurredMaxDaysBack = BankTransfer.PaidOnMaxDaysBack;

    private MoneyMovement()
    {
    }

    private MoneyMovement(
        Guid accountId,
        MoneyMovementKind kind,
        Money amount,
        DateOnly occurredOn,
        int number,
        DateTimeOffset recordedAt,
        string? reason = null,
        Guid? transferId = null,
        Guid? otherAccountId = null,
        Guid? reversesId = null,
        Guid? bankTransferId = null,
        Guid? expenseCategoryId = null)
    {
        if (number < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(number), number, "A row's number starts at 1.");
        }

        AccountId = accountId;
        Kind = kind;
        Amount = amount;
        OccurredOn = occurredOn;
        Number = number;
        RecordedAt = recordedAt;
        Reason = reason;
        TransferId = transferId;
        OtherAccountId = otherAccountId;
        ReversesId = reversesId;
        BankTransferId = bankTransferId;
        ExpenseCategoryId = expenseCategoryId;
    }

    public Guid AccountId { get; private init; }

    public MoneyMovementKind Kind { get; private init; }

    /// <summary>Signed: positive came into the account, negative went out of it.</summary>
    public Money Amount { get; private init; } = null!;

    /// <summary>The workshop's day the money moved, as the bank's own list says it; a row that takes another back repeats its day.</summary>
    public DateOnly OccurredOn { get; private init; }

    /// <summary>
    /// The row's number in its account, 1, 2, 3… with no gap. The last one is the account's revision: a page that did not
    /// see it is refused (Q.13).
    /// </summary>
    public int Number { get; private init; }

    public DateTimeOffset RecordedAt { get; private init; }

    /// <summary>
    /// What money that came in was, or why a row was taken back; always set on those. Of money that went out it is what the
    /// category's name leaves unsaid, and may be null. An opening balance, a transfer and a payment say it themselves.
    /// </summary>
    public string? Reason { get; private init; }

    /// <summary>Shared by the two sides of one transfer, and by the two rows that take them back; null on every other kind.</summary>
    public Guid? TransferId { get; private init; }

    /// <summary>The account the other side of a transfer is in; null on every other kind.</summary>
    public Guid? OtherAccountId { get; private init; }

    /// <summary>The row this one takes back, or null.</summary>
    public Guid? ReversesId { get; private init; }

    /// <summary>
    /// The transfer to a contractor's IBAN a payment is the row of; null on every other kind, and on the row that takes one
    /// back, which sends no money (ADR 0039 point 5).
    /// </summary>
    public Guid? BankTransferId { get; private init; }

    /// <summary>
    /// What money that went out was for, on the row that takes it back too; null on every other kind, and on what was typed
    /// before the categories were there.
    /// </summary>
    public Guid? ExpenseCategoryId { get; private init; }

    public bool IsReversal => ReversesId is not null;

    /// <summary>
    /// <paramref name="amount"/>, more than zero, was in <paramref name="account"/> on the day it was added. An empty
    /// account has no such row. The use case asks first that no other one stands.
    /// </summary>
    public static Result<MoneyMovement> ForOpening(MoneyAccount account, Money amount, int number, DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(account);

        var checkedAmount = CheckAmount(amount);
        if (checkedAmount.IsFailure)
        {
            return checkedAmount.Error;
        }

        return new MoneyMovement(account.Id, MoneyMovementKind.Opening, amount, account.OpenedOn, number, recordedAt);
    }

    /// <summary>
    /// <paramref name="amount"/>, more than zero, came into <paramref name="account"/> on <paramref name="occurredOn"/>, and
    /// <paramref name="reason"/> says what it was.
    /// </summary>
    public static Result<MoneyMovement> ForIn(
        MoneyAccount account,
        Money amount,
        DateOnly occurredOn,
        string? reason,
        int number,
        DateOnly today,
        DateTimeOffset recordedAt)
    {
        var typed = CheckTyped(account, amount, occurredOn, today);
        if (typed.IsFailure)
        {
            return typed.Error;
        }

        var what = CheckReason(reason);
        if (what.IsFailure)
        {
            return what.Error;
        }

        return new MoneyMovement(account.Id, MoneyMovementKind.In, amount, occurredOn, number, recordedAt, what.Value);
    }

    /// <summary>
    /// <paramref name="amount"/>, more than zero, went out of <paramref name="account"/> on <paramref name="occurredOn"/> for
    /// <paramref name="category"/>, and <paramref name="reason"/> may say more; it must when the category's name says nothing.
    /// Nothing is measured against what is in the account: a row that takes it below zero says that another one was not
    /// written, and refused, it would be left out too. Nor is a category refused that was switched off since the page was
    /// opened: the money went for it all the same.
    /// </summary>
    public static Result<MoneyMovement> ForOut(
        MoneyAccount account,
        ExpenseCategory category,
        Money amount,
        DateOnly occurredOn,
        string? reason,
        int number,
        DateOnly today,
        DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(category);

        var typed = CheckTyped(account, amount, occurredOn, today);
        if (typed.IsFailure)
        {
            return typed.Error;
        }

        string? more = null;
        if (category.NeedsReason || !string.IsNullOrWhiteSpace(reason))
        {
            var why = CheckReason(reason);
            if (why.IsFailure)
            {
                return why.Error;
            }

            more = why.Value;
        }

        return new MoneyMovement(
            account.Id, MoneyMovementKind.Out, amount.Negate(), occurredOn, number, recordedAt, more, expenseCategoryId: category.Id);
    }

    /// <summary>
    /// <paramref name="amount"/>, more than zero, moved from one of the workshop's accounts to another on
    /// <paramref name="occurredOn"/>: the row that takes it from the first and the row that puts it in the second, to be
    /// saved together.
    /// </summary>
    public static Result<MoneyTransfer> ForTransfer(
        MoneyAccount from,
        int fromNumber,
        MoneyAccount to,
        int toNumber,
        Money amount,
        DateOnly occurredOn,
        DateOnly today,
        DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);

        if (from.Id == to.Id)
        {
            return MoneyAccountErrors.SameAccount;
        }

        var checkedAmount = CheckAmount(amount);
        if (checkedAmount.IsFailure)
        {
            return checkedAmount.Error;
        }

        // In the opening balance of either, it would be counted twice there.
        var day = CheckDay(occurredOn, today, from, to);
        if (day.IsFailure)
        {
            return day.Error;
        }

        var transferId = Guid.CreateVersion7();
        return new MoneyTransfer(
            new MoneyMovement(
                from.Id, MoneyMovementKind.Transfer, amount.Negate(), occurredOn, fromNumber, recordedAt, transferId: transferId, otherAccountId: to.Id),
            new MoneyMovement(
                to.Id, MoneyMovementKind.Transfer, amount, occurredOn, toNumber, recordedAt, transferId: transferId, otherAccountId: from.Id));
    }

    /// <summary>
    /// The row of <paramref name="transfer"/>, <paramref name="amount"/> sent to a contractor's IBAN out of
    /// <paramref name="account"/>, to be saved with its entry in the contractor's account, whose rules the amount and the
    /// day have passed. One sent before the account was added has no row (<see cref="MoneyAccount.HadBeforeOpening"/>).
    /// </summary>
    public static MoneyMovement ForPayment(
        MoneyAccount account, BankTransfer transfer, Money amount, int number, DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(transfer);

        if (transfer.MoneyAccountId != account.Id || account.HadBeforeOpening(transfer.PaidOn))
        {
            throw new ArgumentException("A payment is a row of the account it left, on a day since that account was added.", nameof(transfer));
        }

        if (CheckAmount(amount).IsFailure)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "The contractor's entry has the same amount and was checked first.");
        }

        return new MoneyMovement(
            account.Id, MoneyMovementKind.Payment, amount.Negate(), transfer.PaidOn, number, recordedAt, bankTransferId: transfer.Id);
    }

    /// <summary>
    /// Takes this row back with <paramref name="reason"/>: a row of its own beside this one, which never changes. The use
    /// case asks first that no other row took it back. A transfer is taken back whole (<see cref="MoneyTransfer.TakeBack"/>),
    /// and a payment with its entry in the contractor's account.
    /// </summary>
    public Result<MoneyMovement> TakeBack(string? reason, int number, DateTimeOffset recordedAt)
    {
        if (Kind == MoneyMovementKind.Transfer)
        {
            throw new InvalidOperationException("The two sides of a transfer are taken back together.");
        }

        return Reverse(reason, number, recordedAt, transferId: null);
    }

    internal Result<MoneyMovement> Reverse(string? reason, int number, DateTimeOffset recordedAt, Guid? transferId)
    {
        // The moment comes from the clock, and the number after the last one: earlier than this row is a bug.
        if (recordedAt < RecordedAt || number <= Number)
        {
            throw new ArgumentOutOfRangeException(nameof(recordedAt), recordedAt, "A row is not taken back before it is written.");
        }

        if (IsReversal)
        {
            return MoneyAccountErrors.MovementReversed;
        }

        var why = CheckReason(reason);
        if (why.IsFailure)
        {
            return why.Error;
        }

        return new MoneyMovement(
            AccountId,
            Kind,
            Amount.Negate(),
            OccurredOn,
            number,
            recordedAt,
            why.Value,
            transferId,
            OtherAccountId,
            Id,
            expenseCategoryId: ExpenseCategoryId);
    }

    /// <summary>More than zero, since the row gives its direction, and at most 15 digits. Another currency is a bug (ADR 0002).</summary>
    private static Result CheckAmount(Money amount)
    {
        ArgumentNullException.ThrowIfNull(amount);

        if (amount.Currency != Currency.Irr)
        {
            throw new ArgumentException("The workshop's accounts are in Rial (ADR 0002).", nameof(amount));
        }

        if (!amount.IsPositive)
        {
            return LedgerErrors.AmountNotPositive;
        }

        return amount.Amount > MaxAmount ? LedgerErrors.AmountTooLarge : Result.Success();
    }

    /// <summary>The amount and the day of money typed by hand.</summary>
    private static Result CheckTyped(MoneyAccount account, Money amount, DateOnly occurredOn, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(account);

        var checkedAmount = CheckAmount(amount);
        return checkedAmount.IsFailure ? checkedAmount : CheckDay(occurredOn, today, account);
    }

    private static Result CheckDay(DateOnly occurredOn, DateOnly today, params ReadOnlySpan<MoneyAccount> accounts)
    {
        if (occurredOn > today)
        {
            return MoneyAccountErrors.OccurredOnFuture;
        }

        if (occurredOn < today.AddDays(-OccurredMaxDaysBack))
        {
            return MoneyAccountErrors.OccurredOnTooOld;
        }

        foreach (var account in accounts)
        {
            if (account.HadBeforeOpening(occurredOn))
            {
                return MoneyAccountErrors.OccurredBeforeOpening;
            }
        }

        return Result.Success();
    }

    private static Result<string> CheckReason(string? reason)
    {
        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return LedgerErrors.ReasonRequired;
        }

        return trimmed.Length > ReasonMaxLength ? LedgerErrors.ReasonTooLong : trimmed;
    }
}
