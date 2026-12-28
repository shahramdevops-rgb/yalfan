using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

/// <summary>
/// Money sent to a contractor's IBAN (task 2.6, ADR 0039): the record behind every advance and
/// every payment, named by its entry in his account. Every advance and payment goes to the IBAN
/// he gave, never in cash (decided 1405/09/06), so there is no method to choose: a transfer is the
/// only one. Until Phase 15 the owner transfers by hand and the operator records it; afterwards a
/// payout item creates this same record, so nothing underneath changes.
/// <para>
/// The IBAN is copied when the transfer is recorded, as a rate is copied onto a work order (ADR
/// 0003): his IBAN may change later, and the record must still say where the money went. It is
/// stored encrypted and shown masked, like every IBAN (ADR 0019). Nothing on it ever changes (the
/// database refuses it); a mistake is taken back by reversing its entry, and the transfer stays as
/// what was recorded.
/// </para>
/// <para>
/// It also says which of the workshop's own accounts the money left (task 7.1c, ADR 0093), whose row
/// is written with it.
/// </para>
/// </summary>
public sealed class BankTransfer : Entity
{
    /// <summary>A bank's tracking number is a few dozen characters at most; longer is a paste gone wrong.</summary>
    public const int BankReferenceMaxLength = 40;

    /// <summary>
    /// How far back the day of a transfer may be: the operator records it the same day or a few
    /// days later, and a month catches a mistyped year, 1404 for 1405 (decided on the plan of 2.6).
    /// </summary>
    public const int PaidOnMaxDaysBack = 30;

    private BankTransfer()
    {
    }

    private BankTransfer(Iban iban, Guid moneyAccountId, string? bankReference, DateOnly paidOn)
    {
        Iban = iban;
        MoneyAccountId = moneyAccountId;
        BankReference = bankReference;
        PaidOn = paidOn;
    }

    /// <summary>The IBAN the money was sent to, copied from his profile when it was recorded.</summary>
    public Iban Iban { get; private init; } = null!;

    /// <summary>
    /// The workshop's bank account it left. Null only on a transfer recorded before the workshop's
    /// accounts were kept (task 7.1c): which one that left was never written down.
    /// </summary>
    public Guid? MoneyAccountId { get; private init; }

    /// <summary>
    /// The bank's tracking number, optional (2.0: the owner does not always have it at hand), so
    /// that a statement can be matched to it later (Phase 15). Digits are kept as Latin digits,
    /// whatever was typed, so the same number always reads the same.
    /// </summary>
    public string? BankReference { get; private init; }

    /// <summary>
    /// The workshop's day the money was sent, which the contractor sees on his bank's message. The
    /// entry's own moment is when it was recorded, which may be a day or two later.
    /// </summary>
    public DateOnly PaidOn { get; private init; }

    /// <summary>
    /// A transfer to <paramref name="iban"/>, the IBAN on his profile now, out of
    /// <paramref name="from"/>, a bank account of the workshop's, on <paramref name="paidOn"/>: today
    /// or a day of the last month, never ahead of <paramref name="today"/>, the workshop's day.
    /// </summary>
    public static Result<BankTransfer> Create(Iban iban, MoneyAccount from, string? bankReference, DateOnly paidOn, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(iban);
        ArgumentNullException.ThrowIfNull(from);

        if (from.Kind != MoneyAccountKind.Bank)
        {
            throw new ArgumentException("A transfer leaves a bank account: nobody is paid in cash (1405/09/06).", nameof(from));
        }

        if (paidOn > today)
        {
            return LedgerErrors.PaidOnFuture;
        }

        if (paidOn < today.AddDays(-PaidOnMaxDaysBack))
        {
            return LedgerErrors.PaidOnTooOld;
        }

        var reference = bankReference is null ? null : Digits.ToLatin(bankReference).Trim();
        if (reference?.Length > BankReferenceMaxLength)
        {
            return LedgerErrors.BankReferenceTooLong;
        }

        return new BankTransfer(iban, from.Id, string.IsNullOrEmpty(reference) ? null : reference, paidOn);
    }
}
