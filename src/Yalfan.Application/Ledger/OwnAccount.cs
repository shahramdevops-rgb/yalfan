using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>
/// The account of the contractor making the request, as his app shows it to him (ADR 0047): what
/// his printed statement and his settlements' receipts say (ADR 0040 points 34 to 36), added up by
/// the same code as the panel's account, so he and the office never read two figures. Its own
/// records, never the panel's <see cref="ContractorAccount"/>, so a field added there for the
/// office never reaches him unseen: no revision, no list to settle from, no IBAN but the masked
/// one each transfer was sent to.
/// <para>
/// <see cref="Balance"/> is in Rial: positive what the workshop owes him, negative what he owes,
/// such as an advance larger than the work checked so far. Every entry, in the order saved, and
/// every settlement, in the order made: a few hundred entries a year, so the account is whole, with
/// no paging, which would also part a reversal from the entry it takes back.
/// </para>
/// </summary>
public sealed record OwnAccount(long Balance, IReadOnlyList<OwnLedgerEntry> Entries, IReadOnlyList<OwnSettlement> Settlements);

/// <summary>
/// One entry of his account, as his statement says it (ADR 0040 point 34). <see cref="Amount"/>
/// carries its sign (positive adds to what he is owed). An entry taken back names its reversal
/// (<see cref="ReversedBy"/>); the reversal names it (<see cref="Reverses"/>) and says why
/// (<see cref="Reason"/>). A work entry says what it pays (<see cref="PayLine"/>), an advance or a
/// payment where the money went (<see cref="Transfer"/>), a deduction why, a credit why and the
/// work order it makes right (<see cref="WorkOrder"/>).
/// </summary>
public sealed record OwnLedgerEntry(
    Guid Id,
    LedgerEntryKind Kind,
    long Amount,
    DateTimeOffset RecordedAt,
    Guid? Reverses,
    Guid? ReversedBy,
    string? Reason,
    OwnPayLine? PayLine,
    OwnTransfer? Transfer,
    OwnEntryWorkOrder? WorkOrder);

/// <summary>
/// What a work entry pays: the row of his work order, its good <see cref="Pieces"/> and the work
/// order's copied <see cref="Rate"/> in Rial, «برگهٔ کار ۱۲، تحویل ۲، ۹۲ تکه × ۱۲۰٬۰۰۰ ریال».
/// </summary>
public sealed record OwnPayLine(Guid WorkOrderId, int WorkOrderNumber, int DeliveryNumber, int Pieces, long Rate);

/// <summary>
/// Where an advance or a payment went: the day it was sent, his IBAN as it was then, masked as on
/// every screen (ADR 0019), and the bank's tracking number when it was typed.
/// </summary>
public sealed record OwnTransfer(DateOnly PaidOn, string MaskedIban, string? BankReference);

/// <summary>The work order of his a credit makes right (ADR 0041): «کم‌پرداخت برگهٔ کار ۱۲».</summary>
public sealed record OwnEntryWorkOrder(Guid Id, int Number);

/// <summary>
/// One of his settlements, as its receipt says it (ADR 0040 point 36): its number and moment, the
/// work of its work orders and his balance at that moment, both added up from the entries, in Rial.
/// </summary>
public sealed record OwnSettlement(
    Guid Id,
    int Number,
    DateTimeOffset RecordedAt,
    long Work,
    long Balance,
    IReadOnlyList<OwnSettledWorkOrder> WorkOrders);

/// <summary>
/// One work order of a settlement: what it sews, as the model and part read now, its good pieces,
/// its copied rate and their pay, «برگهٔ کار ۱۲، دستهٔ کولهٔ ۱۴، ۹۲ تکه × ۱۲۰٬۰۰۰ ریال».
/// </summary>
public sealed record OwnSettledWorkOrder(
    Guid Id,
    int Number,
    int ModelNumber,
    string ModelName,
    string Part,
    int Pieces,
    long Rate,
    long Work);

/// <summary>Turns the account as the panel reads it into what his app shows him, field by field.</summary>
internal static class OwnAccounts
{
    public static OwnAccount From(ContractorAccount account) =>
        new(
            account.Balance,
            account.Entries
                .Select(entry => new OwnLedgerEntry(
                    entry.Id,
                    entry.Kind,
                    entry.Amount,
                    entry.RecordedAt,
                    entry.Reverses,
                    entry.ReversedBy,
                    entry.Reason,
                    entry.PayLine is { } line
                        ? new OwnPayLine(line.WorkOrderId, line.WorkOrderNumber, line.DeliveryNumber, line.Pieces, line.Rate)
                        : null,
                    entry.Transfer is { } transfer ? new OwnTransfer(transfer.PaidOn, transfer.MaskedIban, transfer.BankReference) : null,
                    entry.WorkOrder is { } workOrder ? new OwnEntryWorkOrder(workOrder.Id, workOrder.Number) : null))
                .ToList(),
            account.Settlements
                .Select(settlement => new OwnSettlement(
                    settlement.Id,
                    settlement.Number,
                    settlement.RecordedAt,
                    settlement.Work,
                    settlement.Balance,
                    settlement.WorkOrders
                        .Select(workOrder => new OwnSettledWorkOrder(
                            workOrder.Id,
                            workOrder.Number,
                            workOrder.Product.Number,
                            workOrder.Product.Name,
                            workOrder.Part.Name,
                            workOrder.Pieces,
                            workOrder.Rate,
                            workOrder.Work))
                        .ToList()))
                .ToList());
}
