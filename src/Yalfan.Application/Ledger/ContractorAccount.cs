using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>
/// A contractor's account as the panel reads it (ADR 0037): every entry in the order they were
/// saved, and the balance added up from them. Amounts are in Rial. A positive
/// <see cref="Balance"/> is what the workshop owes him; a negative one is what he owes, such as an
/// advance larger than the work checked so far, taken from his next work.
/// <para>
/// <see cref="Revision"/> goes back with every entry typed in the account, so a page that did not
/// see the last one is refused (Q.13, ADR 0039); it counts the typed entries, so a check arriving
/// meanwhile does not move it. <see cref="ReworkOutstanding"/> is the pieces he still has out to be
/// fixed: the page warns before he is paid, and lets the owner pay anyway (decided 1405/09/06).
/// </para>
/// </summary>
public sealed record ContractorAccount(
    AccountContractor Contractor,
    long Balance,
    int Revision,
    int ReworkOutstanding,
    IReadOnlyList<LedgerEntryDetails> Entries);

/// <summary>
/// One entry of an account. <see cref="Amount"/> carries its sign (positive adds to what he is
/// owed). An entry taken back names the reversal (<see cref="ReversedBy"/>); a reversal names the
/// entry it takes back (<see cref="Reverses"/>) and why (<see cref="Reason"/>). Both stay, so a
/// mistake and its fix are visible. A work entry says what it pays (<see cref="PayLine"/>), an
/// advance or a payment where the money went (<see cref="Transfer"/>), and a deduction what it is
/// for (<see cref="Reason"/>).
/// </summary>
public sealed record LedgerEntryDetails(
    Guid Id,
    LedgerEntryKind Kind,
    long Amount,
    DateTimeOffset RecordedAt,
    Guid? Reverses,
    Guid? ReversedBy,
    string? Reason,
    PayLine? PayLine,
    TransferDetails? Transfer);

/// <summary>
/// What a work entry pays (task 2.5, ADR 0038): the delivery row of a work order, its good
/// <see cref="Pieces"/> and the work order's copied <see cref="Rate"/> in Rial, so the entry reads
/// «برگه‌ی ۱۲، تحویل ۲، ۹۲ تکه × ۱۲۰٬۰۰۰ ریال» and the contractor can check it against his slip.
/// Pieces × rate is the entry's amount, negated on a reversal, whose row repeats its check's counts.
/// </summary>
public sealed record PayLine(Guid WorkOrderId, int WorkOrderNumber, int DeliveryNumber, int Pieces, long Rate);

/// <summary>
/// Where an advance or a payment went (task 2.6, ADR 0039): the day it was sent, the IBAN it was
/// sent to, as it was then and masked as on every screen (ADR 0019), and the bank's tracking
/// number when it was typed.
/// </summary>
public sealed record TransferDetails(DateOnly PaidOn, string MaskedIban, string? BankReference);

/// <summary>
/// The contractor whose account it is, with his active flag (ADR 0022): a switched-off contractor
/// keeps his account. <see cref="MaskedIban"/> is the IBAN on his profile now, masked as on every
/// screen, so the payment form shows where the money goes; null refuses an advance or a payment.
/// </summary>
public sealed record AccountContractor(Guid Id, string FullName, bool IsActive, string? MaskedIban);
