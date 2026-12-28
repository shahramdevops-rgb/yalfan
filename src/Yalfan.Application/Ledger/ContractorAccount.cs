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
/// It counts only the work orders not settled, as a settled one has none out (ADR 0040).
/// </para>
/// <para>
/// <see cref="UnsettledWorkOrders"/> are the work orders to tick for a settlement, and
/// <see cref="Settlements"/> the ones made (task 2.7, ADR 0040).
/// </para>
/// </summary>
public sealed record ContractorAccount(
    AccountContractor Contractor,
    long Balance,
    int Revision,
    int ReworkOutstanding,
    IReadOnlyList<LedgerEntryDetails> Entries,
    IReadOnlyList<UnsettledWorkOrder> UnsettledWorkOrders,
    IReadOnlyList<SettlementDetails> Settlements);

/// <summary>
/// One entry of an account. <see cref="Amount"/> carries its sign (positive adds to what he is
/// owed). An entry taken back names the reversal (<see cref="ReversedBy"/>); a reversal names the
/// entry it takes back (<see cref="Reverses"/>) and why (<see cref="Reason"/>). Both stay, so a
/// mistake and its fix are visible. A work entry says what it pays (<see cref="PayLine"/>), an
/// advance or a payment where the money went (<see cref="Transfer"/>), a deduction what it is for
/// (<see cref="Reason"/>), and a credit what it is for and the work order it makes right
/// (<see cref="WorkOrder"/>, task 2.7b).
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
    TransferDetails? Transfer,
    EntryWorkOrder? WorkOrder);

/// <summary>
/// What a work entry pays (task 2.5, ADR 0038): the delivery row of a work order, its good
/// <see cref="Pieces"/> and the work order's copied <see cref="Rate"/> in Rial, so the entry reads
/// «برگهٔ کار ۱۲، تحویل ۲، ۹۲ تکه × ۱۲۰٬۰۰۰ ریال» and the contractor can check it against his slip.
/// Pieces × rate is the entry's amount, negated on a reversal, whose row repeats its check's counts.
/// </summary>
public sealed record PayLine(Guid WorkOrderId, int WorkOrderNumber, int DeliveryNumber, int Pieces, long Rate);

/// <summary>
/// The work order a credit makes right (task 2.7b, ADR 0041), so the entry reads «کم‌پرداخت برگهٔ کار ۱۲»
/// and the contractor finds it on his slip. Its reversal names none: the entry it takes back does.
/// </summary>
public sealed record EntryWorkOrder(Guid Id, int Number);

/// <summary>
/// Where an advance or a payment went (task 2.6, ADR 0039): the day it was sent, the IBAN it was
/// sent to, as it was then and masked as on every screen (ADR 0019), and the bank's tracking
/// number when it was typed. <see cref="FromAccount"/> is the workshop's account it left (task 7.1c),
/// null for one recorded before those were kept; for the office only, never in his app (ADR 0047).
/// </summary>
public sealed record TransferDetails(DateOnly PaidOn, string MaskedIban, string? BankReference, PaymentAccount? FromAccount);

/// <summary>
/// One of the workshop's bank accounts as the person who records a payment knows it (task 7.1c, ADR
/// 0093): its name alone, never what is in it, because the operator records payments too.
/// </summary>
public sealed record PaymentAccount(Guid Id, string Name);

/// <summary>
/// The contractor whose account it is, with his active flag (ADR 0022): a switched-off contractor
/// keeps his account. <see cref="MaskedIban"/> is the IBAN on his profile now, masked as on every
/// screen, so the payment form shows where the money goes; null refuses an advance or a payment.
/// </summary>
public sealed record AccountContractor(Guid Id, string FullName, bool IsActive, string? MaskedIban);

/// <summary>
/// A work order of his not settled yet, in the list a settlement is ticked from (ADR 0040), in the
/// order of its number. Cancelled work orders and those whose every piece was moved before any
/// came back hold nothing to settle and are not listed. <see cref="Work"/> is what its standing
/// checks earned: <see cref="Accepted"/> × its copied <see cref="Rate"/>, in Rial.
/// <see cref="IsSettleable"/> is false while pieces are still with him (<see cref="Outstanding"/>,
/// of which <see cref="ReworkOutstanding"/> are out to be fixed). The page sends back
/// <see cref="Revision"/> with each work order it ticks, so a work order changed meanwhile refuses
/// the settlement instead of being settled unseen. <see cref="Product"/> and <see cref="Part"/>
/// say what it sews, because the operator knows a slip by its job, not by its number (task 2.10b).
/// </summary>
public sealed record UnsettledWorkOrder(
    Guid Id,
    int Number,
    WorkOrderModel Product,
    WorkOrderPart Part,
    int Revision,
    int Accepted,
    int Rejected,
    long Rate,
    long Work,
    int Outstanding,
    int ReworkOutstanding,
    bool IsSettleable);

/// <summary>
/// A settlement as the account shows it (ADR 0040), in the order they were made. Neither amount is
/// stored; both are added up from the entries: <see cref="Work"/> is the pay lines of its work
/// orders, which can no longer change, and <see cref="Balance"/> the account's balance at its
/// moment, every entry recorded up to <see cref="RecordedAt"/> (positive what the workshop owed
/// him then, negative what he owed). Amounts are in Rial.
/// </summary>
public sealed record SettlementDetails(
    Guid Id,
    int Number,
    DateTimeOffset RecordedAt,
    long Work,
    long Balance,
    IReadOnlyList<SettledWorkOrder> WorkOrders);

/// <summary>
/// One work order of a settlement, as its receipt reads it: «برگهٔ کار ۱۲، دسته‌ی کوله‌ی ۱۴، ۹۲ تکه ×
/// ۱۲۰٬۰۰۰ ریال». <see cref="Pieces"/> are its good pieces and <see cref="Work"/> their pay, from its
/// pay lines.
/// </summary>
public sealed record SettledWorkOrder(Guid Id, int Number, WorkOrderModel Product, WorkOrderPart Part, int Pieces, long Rate, long Work);

/// <summary>
/// The model a work order's part belongs to, as the account names it (task 2.10b): its number and
/// its Persian name, as they read now. A model is never deleted, so a settled work order still has one.
/// </summary>
public sealed record WorkOrderModel(Guid Id, int Number, string Name);

/// <summary>The part of the model a work order sews, as the account names it (task 2.10b).</summary>
public sealed record WorkOrderPart(Guid Id, string Name);
