using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>
/// A contractor's account as the panel reads it (ADR 0037): every entry in the order they were
/// saved, and the balance added up from them. Amounts are in Rial. A positive
/// <see cref="Balance"/> is what the workshop owes him; a negative one is what he owes, such as an
/// advance larger than the work checked so far, taken from his next work.
/// </summary>
public sealed record ContractorAccount(
    AccountContractor Contractor,
    long Balance,
    IReadOnlyList<LedgerEntryDetails> Entries);

/// <summary>
/// One entry of an account. <see cref="Amount"/> carries its sign (positive adds to what he is
/// owed). An entry taken back names the reversal (<see cref="ReversedBy"/>); a reversal names the
/// entry it takes back (<see cref="Reverses"/>) and why (<see cref="Reason"/>). Both stay, so a
/// mistake and its fix are visible. A work entry says what it pays (<see cref="PayLine"/>).
/// </summary>
public sealed record LedgerEntryDetails(
    Guid Id,
    LedgerEntryKind Kind,
    long Amount,
    DateTimeOffset RecordedAt,
    Guid? Reverses,
    Guid? ReversedBy,
    string? Reason,
    PayLine? PayLine);

/// <summary>
/// What a work entry pays (task 2.5, ADR 0038): the delivery row of a work order, its good
/// <see cref="Pieces"/> and the work order's copied <see cref="Rate"/> in Rial, so the entry reads
/// «برگه‌ی ۱۲، تحویل ۲، ۹۲ تکه × ۱۲۰٬۰۰۰ ریال» and the contractor can check it against his slip.
/// Pieces × rate is the entry's amount, negated on a reversal, whose row repeats its check's counts.
/// </summary>
public sealed record PayLine(Guid WorkOrderId, int WorkOrderNumber, int DeliveryNumber, int Pieces, long Rate);

/// <summary>The contractor whose account it is, with his active flag (ADR 0022): a switched-off contractor keeps his account.</summary>
public sealed record AccountContractor(Guid Id, string FullName, bool IsActive);
