using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Notifications;

/// <summary>
/// A contractor's messages on the events of his work and his money (task 10.5, ADR 0056;
/// `docs/design/sms.md`), and on a work order of his found late (task 10.5b, ADR 0057): the
/// Notifications module's own way in for Production's and the Ledger's use cases, as pay lines are
/// the Ledger's for Production (ARCHITECTURE.md 5). Each use case calls
/// it after its change is made and before its save, so the message is stored by the same save as
/// the event (ADR 0054): a refused event queues nothing. The message goes to the mobile on his
/// profile now, whether he is active or not (decided on 10.5's plan: a payment or a deduction is
/// true for him either way). Each call reads the switch on the caller's DbContext, so it is
/// awaited before the next query (<see cref="IOutgoingSms.AddAsync"/>).
/// </summary>
internal sealed class ContractorNotices(IAppDbContext db, IOutgoingSms sms)
{
    /// <summary>A work order issued to him, or the pieces moved to him on a new one (decided on 10.5's plan).</summary>
    public Task WorkOrderIssuedAsync(WorkOrder workOrder, CancellationToken cancellationToken) =>
        AddAsync(
            workOrder.ContractorId,
            SmsKinds.WorkOrderIssued,
            new()
            {
                ["number"] = Whole(workOrder.Number),
                ["pieces"] = Whole(workOrder.Quantity),
                ["dueOn"] = workOrder.DueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            cancellationToken);

    /// <summary>A delivery checked (ADR 0035): its counts and its pay line, good pieces × the work order's rate (ADR 0038).</summary>
    public Task DeliveryCheckedAsync(WorkOrder workOrder, WorkOrderDelivery check, CancellationToken cancellationToken) =>
        AddAsync(workOrder.ContractorId, SmsKinds.DeliveryChecked, CheckValues(workOrder, check), cancellationToken);

    /// <summary>
    /// A check corrected: the right counts and their pay. A check only taken back (it was typed on
    /// the wrong work order) carries zeros, which the words say as the check taken back.
    /// </summary>
    public Task CheckCorrectedAsync(WorkOrder workOrder, DeliveryCorrection correction, CancellationToken cancellationToken) =>
        AddAsync(workOrder.ContractorId, SmsKinds.CheckCorrected, CheckValues(workOrder, correction.Check), cancellationToken);

    /// <summary>A work order cancelled (ADR 0036).</summary>
    public Task WorkOrderCancelledAsync(WorkOrder workOrder, CancellationToken cancellationToken) =>
        AddAsync(workOrder.ContractorId, SmsKinds.WorkOrderCancelled, new() { ["number"] = Whole(workOrder.Number) }, cancellationToken);

    /// <summary>
    /// An entry typed on his account (ADR 0039, ADR 0041): a payment, an advance, a deduction or a
    /// credit, the amount as typed. A credit names its work order.
    /// </summary>
    public Task EntryTypedAsync(LedgerEntry entry, int? workOrderNumber, CancellationToken cancellationToken)
    {
        var kind = KindOf(entry);
        var values = new Dictionary<string, string> { ["amount"] = Amount(entry) };
        if (kind == SmsKinds.Credit)
        {
            values["number"] = Whole(workOrderNumber ?? throw new ArgumentNullException(nameof(workOrderNumber), "A credit names its work order."));
        }

        return AddAsync(entry.ContractorId, kind, values, cancellationToken);
    }

    /// <summary>An entry typed by mistake and taken back (ADR 0039, ADR 0041): its kind and its amount.</summary>
    public Task EntryReversedAsync(LedgerEntry entry, CancellationToken cancellationToken) =>
        AddAsync(
            entry.ContractorId,
            SmsKinds.EntryReversed,
            new() { ["entry"] = KindOf(entry), ["amount"] = Amount(entry) },
            cancellationToken);

    /// <summary>
    /// A work order past its return day with pieces still with him (task 10.5b, ADR 0057): its
    /// number and those pieces, rework included, as the work not returned lists them (ADR 0043).
    /// Answers whether it was queued: not while «دیرکرد» is off.
    /// </summary>
    public Task<bool> WorkOrderLateAsync(WorkOrder workOrder, CancellationToken cancellationToken) =>
        AddAsync(
            workOrder.ContractorId,
            SmsKinds.WorkOrderLate,
            new() { ["number"] = Whole(workOrder.Number), ["pieces"] = Whole(workOrder.Outstanding) },
            cancellationToken);

    private async Task<bool> AddAsync(Guid contractorId, string kind, Dictionary<string, string> values, CancellationToken cancellationToken)
    {
        // A contractor is never deleted, so the one an event names is found.
        var mobile = await db.Contractors.AsNoTracking()
            .Where(contractor => contractor.Id == contractorId)
            .Select(contractor => contractor.MobileNumber)
            .SingleAsync(cancellationToken);

        return await sms.AddAsync(new SmsMessage(mobile, kind, values), cancellationToken);
    }

    private static Dictionary<string, string> CheckValues(WorkOrder workOrder, WorkOrderDelivery? check) => new()
    {
        ["number"] = Whole(workOrder.Number),
        ["accepted"] = Whole(check?.Accepted ?? 0),
        ["rework"] = Whole(check?.Rework ?? 0),
        ["rejected"] = Whole(check?.Rejected ?? 0),
        ["pay"] = Whole(check is null ? 0 : workOrder.PayFor(check).Amount),
    };

    /// <summary>The message a typed entry is told by, and the name an entry taken back is told by.</summary>
    private static string KindOf(LedgerEntry entry) => entry.Kind switch
    {
        LedgerEntryKind.Payment => SmsKinds.Payment,
        LedgerEntryKind.Advance => SmsKinds.Advance,
        LedgerEntryKind.Deduction => SmsKinds.Deduction,
        LedgerEntryKind.Credit => SmsKinds.Credit,
        _ => throw new ArgumentException("Only a typed entry is told: a work entry's message is its check's.", nameof(entry)),
    };

    /// <summary>The entry's amount as the person typed it: entries are signed (ADR 0037), a message never is.</summary>
    private static string Amount(LedgerEntry entry) => Whole(Math.Abs(entry.Amount.Amount));

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);
}
