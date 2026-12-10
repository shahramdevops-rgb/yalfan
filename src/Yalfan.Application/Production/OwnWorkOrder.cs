using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>
/// A work order as the contractor's app shows it to the contractor it was given to (ADR 0047): what
/// his slip says (ADR 0003 point 26) and what has come back of it, as the panel counts it. Its own
/// record, never the panel's <see cref="WorkOrderDetails"/>, so a field added there for the office
/// never reaches him unseen. <b>Never</b> the model's rate, which would tell him that his differs
/// (ADR 0003 point 26), nor another contractor's name or work order, nor the revision.
/// <para>
/// <see cref="Rate"/> is what each good piece pays him, copied on the day of issue, in Rial. The
/// model, its part and the part's kind of work (<see cref="Stage"/>) read as they read now, as on
/// the panel. <see cref="IsLate"/> when pieces are still with him after <see cref="DueOn"/>, by the
/// workshop's today (ADR 0042). Of <see cref="Quantity"/>: <see cref="Accepted"/> good,
/// <see cref="Rejected"/> beyond repair, <see cref="Outstanding"/> still with him (of which
/// <see cref="ReworkOutstanding"/> are back with him to be fixed), <see cref="TakenBack"/> taken
/// back, moved to someone else or by a cancellation (<see cref="IsCancelled"/>), without saying to
/// whom. <see cref="SettlementNumber"/> once it is settled («تسویهٔ ۳», ADR 0040).
/// </para>
/// </summary>
public sealed record OwnWorkOrder(
    Guid Id,
    int Number,
    int ProductionOrderNumber,
    int ModelNumber,
    string ModelName,
    string Part,
    string Stage,
    int Quantity,
    long Rate,
    DateTimeOffset IssuedAt,
    DateOnly DueOn,
    bool IsLate,
    int Accepted,
    int Rejected,
    int Outstanding,
    int ReworkOutstanding,
    int TakenBack,
    bool IsCancelled,
    int? SettlementNumber);

/// <summary>
/// Every work order ever given to him, the newest first (ADR 0047): a few dozen a year, so the
/// list is whole, with no paging. The app sorts out those with pieces still with him
/// (<see cref="OwnWorkOrder.Outstanding"/>) from the finished ones.
/// </summary>
public sealed record OwnWork(IReadOnlyList<OwnWorkOrder> WorkOrders);

/// <summary>One of his work orders with its rows, in the order they were written (ADR 0047).</summary>
public sealed record OwnWorkOrderDetails(OwnWorkOrder WorkOrder, IReadOnlyList<OwnWorkOrderRow> Rows);

/// <summary>
/// One row of his work order, of its <see cref="Kind"/> (ADR 0035, ADR 0036), numbered as on the
/// panel. A check taken back names the row that took it back (<see cref="ReversedBy"/>); that
/// reversal names the check (<see cref="Reverses"/>), repeats its counts and says why
/// (<see cref="Reason"/>). A move and a cancellation count the pieces taken back
/// (<see cref="TakenBack"/>); a move never says to whom, a cancellation says why. The reasons
/// typed in the office are shown to him, as his printed statement shows the account's (decided on
/// the plan of 10.3, 1405/09/19).
/// </summary>
public sealed record OwnWorkOrderRow(
    int Number,
    DeliveryKind Kind,
    int Accepted,
    int Rework,
    int Rejected,
    int TakenBack,
    DateTimeOffset RecordedAt,
    int? Reverses,
    int? ReversedBy,
    string? Reason);

/// <summary>Answers a contractor's own work orders as his app shows them (ADR 0047).</summary>
internal static class OwnWorkOrders
{
    /// <summary>
    /// The work orders given, loaded with their rows and all of one contractor, in the order given,
    /// as of <paramref name="today"/>, the workshop's day. Orders, models, parts, stages and
    /// settlements are never deleted, so each is found.
    /// </summary>
    public static async Task<List<OwnWorkOrder>> SummariesAsync(
        IAppDbContext db, IReadOnlyList<WorkOrder> workOrders, DateOnly today, CancellationToken cancellationToken)
    {
        if (workOrders.Count == 0)
        {
            return [];
        }

        var orderIds = workOrders.Select(workOrder => workOrder.ProductionOrderId).Distinct().ToList();
        var orders = await db.ProductionOrders.AsNoTracking()
            .Where(order => orderIds.Contains(order.Id))
            .Select(order => new { order.Id, order.Number, order.ProductId })
            .ToDictionaryAsync(order => order.Id, cancellationToken);

        var productIds = orders.Values.Select(order => order.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .Select(product => new { product.Id, product.Number, product.PersianName })
            .ToDictionaryAsync(product => product.Id, cancellationToken);

        var partIds = workOrders.Select(workOrder => workOrder.PartId).Distinct().ToList();
        var parts = await db.ProductParts.AsNoTracking()
            .Where(part => partIds.Contains(part.Id))
            .Select(part => new { part.Id, part.Name, part.StageId })
            .ToDictionaryAsync(part => part.Id, cancellationToken);

        var stageIds = parts.Values.Where(part => part.StageId != null).Select(part => part.StageId!.Value).Distinct().ToList();
        var stages = await db.Stages.AsNoTracking()
            .Where(stage => stageIds.Contains(stage.Id))
            .ToDictionaryAsync(stage => stage.Id, stage => stage.Name, cancellationToken);

        var settlementIds = workOrders.Where(workOrder => workOrder.SettlementId != null).Select(workOrder => workOrder.SettlementId!.Value).ToList();
        var settlements = settlementIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await db.Settlements.AsNoTracking()
                .Where(settlement => settlementIds.Contains(settlement.Id))
                .ToDictionaryAsync(settlement => settlement.Id, settlement => settlement.Number, cancellationToken);

        return workOrders
            .Select(workOrder =>
            {
                var order = orders[workOrder.ProductionOrderId];
                var product = products[order.ProductId];
                var part = parts[workOrder.PartId];

                // A work order is only ever of an outside part, which names its kind of work (ADR 0033).
                var stage = stages[part.StageId!.Value];

                return new OwnWorkOrder(
                    workOrder.Id,
                    workOrder.Number,
                    order.Number,
                    product.Number,
                    product.PersianName,
                    part.Name,
                    stage,
                    workOrder.Quantity,
                    workOrder.Rate.Amount,
                    workOrder.IssuedAt,
                    workOrder.DueOn,
                    workOrder.IsLateOn(today),
                    workOrder.Accepted,
                    workOrder.Rejected,
                    workOrder.Outstanding,
                    workOrder.ReworkOutstanding,
                    workOrder.TakenBack,
                    workOrder.IsCancelled,
                    workOrder.SettlementId is { } settlement ? settlements[settlement] : null);
            })
            .ToList();
    }

    /// <summary>The work order's rows as his app shows them: no move names the work order or the contractor it went to.</summary>
    public static List<OwnWorkOrderRow> Rows(WorkOrder workOrder)
    {
        var rows = workOrder.Deliveries;
        var numbers = rows.ToDictionary(row => row.Id, row => row.Number);
        var reversedBy = rows.Where(row => row.IsReversal).ToDictionary(row => row.ReversesId!.Value, row => row.Number);

        return rows
            .Select(row => new OwnWorkOrderRow(
                row.Number,
                row.Kind,
                row.Accepted,
                row.Rework,
                row.Rejected,
                row.TakenBack,
                row.RecordedAt,
                row.ReversesId is { } reverses ? numbers[reverses] : null,
                reversedBy.TryGetValue(row.Id, out var reversal) ? reversal : null,
                row.Reason))
            .ToList();
    }
}
