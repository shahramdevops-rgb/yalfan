namespace Yalfan.Domain.Production;

/// <summary>
/// Where one outside part of an order stands (task 2.8, ADR 0042), added up from the order's work
/// orders of that part with the same counts the pay and the settlement read, so it never disagrees
/// with them. The pieces it holds are always <c>Given = Accepted + Rejected + Out</c>.
/// </summary>
/// <param name="Part">The model's outside part.</param>
/// <param name="Given">
/// The pieces its work orders hold: given out less taken back (ADR 0036), so pieces moved to
/// another contractor are counted once, on the work order that has them.
/// </param>
/// <param name="Left">The pieces still to give out: the order's pieces less <paramref name="Given"/>, as issuing counts them.</param>
/// <param name="Out">The pieces still with the contractors, rework included.</param>
/// <param name="Rework">Of <paramref name="Out"/>, those sent back to be fixed.</param>
/// <param name="Late">Of <paramref name="Out"/>, those on work orders whose due day has passed.</param>
/// <param name="Accepted">The pieces that came back good: sewn and checked.</param>
/// <param name="Rejected">The pieces that came back and cannot be fixed.</param>
public sealed record PartProgress(
    ProductPart Part,
    int Given,
    int Left,
    int Out,
    int Rework,
    int Late,
    int Accepted,
    int Rejected);

/// <summary>
/// How far an order has come (task 2.8, ADR 0042), read in one place so "300 ordered, 300 cut,
/// 220 sewn, 180 ready" comes from one answer. Only what is recorded is counted: the order's
/// pieces, the two counts typed on it, and the outside parts' work orders. Inside work (ironing,
/// the hardware and its fitting, packing) gets no work order, so it is counted only by the ready
/// count typed on the order; in-house sewing is not counted (decided 1405/09/08).
/// </summary>
/// <param name="Ordered">The order's pieces, all its sizes together.</param>
/// <param name="Cut">The pieces cut, as typed, or null while not typed.</param>
/// <param name="Sewn">
/// The bags whose every outside part came back good: the fewest good pieces over the model's
/// outside parts that are switched on, since each bag needs every one of them and pieces are not
/// told apart. Null when the model has no such part, so nothing of it is sewn outside.
/// </param>
/// <param name="Ready">The bags ready, as typed, or null while not typed.</param>
/// <param name="Parts">
/// The model's outside parts that are switched on, and any other with work on this order (a part
/// switched off since keeps its numbers), in the model's order of parts.
/// </param>
public sealed record OrderProgress(
    int Ordered,
    int? Cut,
    int? Sewn,
    int? Ready,
    IReadOnlyList<PartProgress> Parts)
{
    /// <summary>
    /// Adds up <paramref name="order"/>'s progress. <paramref name="modelParts"/> are every part of
    /// its model, switched-off and inside ones included; <paramref name="workOrders"/> every work
    /// order of the order, with their rows. <paramref name="today"/> is the workshop's day, for the
    /// late pieces.
    /// </summary>
    public static OrderProgress Of(
        ProductionOrder order,
        IReadOnlyCollection<ProductPart> modelParts,
        IReadOnlyCollection<WorkOrder> workOrders,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(modelParts);
        ArgumentNullException.ThrowIfNull(workOrders);

        if (modelParts.Any(part => part.ProductId != order.ProductId))
        {
            throw new ArgumentException("The parts given are not all of the order's model.", nameof(modelParts));
        }

        if (workOrders.Any(workOrder => workOrder.ProductionOrderId != order.Id))
        {
            throw new ArgumentException("The work orders given are not all of this order.", nameof(workOrders));
        }

        // A cancelled work order holds nothing (every piece taken back, ADR 0036), so it neither
        // adds to a part nor keeps a switched-off part on the list.
        var byPart = workOrders
            .Where(workOrder => !workOrder.IsCancelled)
            .ToLookup(workOrder => workOrder.PartId);

        var parts = ProductPart.InOrder(modelParts)
            .Where(part => part.Place == PartPlace.Outside && (part.IsActive || byPart.Contains(part.Id)))
            .Select(part => Of(order, part, byPart[part.Id].ToList(), today))
            .ToList();

        var counted = parts.Where(progress => progress.Part.IsActive).ToList();
        int? sewn = counted.Count == 0 ? null : counted.Min(progress => progress.Accepted);

        return new OrderProgress(order.TotalQuantity, order.CutCount, sewn, order.ReadyCount, parts);
    }

    private static PartProgress Of(ProductionOrder order, ProductPart part, List<WorkOrder> workOrders, DateOnly today)
    {
        var given = workOrders.Sum(workOrder => workOrder.Given);
        return new PartProgress(
            part,
            given,
            order.PiecesLeft(part, workOrders),
            workOrders.Sum(workOrder => workOrder.Outstanding),
            workOrders.Sum(workOrder => workOrder.ReworkOutstanding),
            workOrders.Where(workOrder => workOrder.IsLateOn(today)).Sum(workOrder => workOrder.Outstanding),
            workOrders.Sum(workOrder => workOrder.Accepted),
            workOrders.Sum(workOrder => workOrder.Rejected));
    }
}
