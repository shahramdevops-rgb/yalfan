using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Catalog;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>
/// A production order as the panel shows it (ADR 0034). <see cref="Revision"/> goes back with
/// every change, so a save from a stale page is refused. <see cref="IsStarted"/> is true once any
/// work order was issued from it, read from the work orders: its pieces then no longer change
/// (ADR 0003). <see cref="Progress"/> is how far it has come (task 2.8, ADR 0042),
/// in the same answer, so the order's page reads it with the revision its counts are saved with.
/// </summary>
public sealed record ProductionOrderDetails(
    Guid Id,
    int Number,
    int Revision,
    ProductionOrderStatus Status,
    bool IsStarted,
    OrderModel Product,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt,
    int TotalQuantity,
    IReadOnlyList<ProductionOrderLineDetails> Lines,
    OrderProgressDetails Progress);

/// <summary>
/// How far the order has come (ADR 0042): its pieces, the pieces cut and the bags ready as typed
/// (null while not typed), the bags whose every outside part came back good (null when the model
/// has no outside part switched on), and each outside part's numbers.
/// </summary>
public sealed record OrderProgressDetails(int Ordered, int? Cut, int? Sewn, int? Ready, IReadOnlyList<PartProgressDetails> Parts);

/// <summary>
/// One outside part's numbers on the order (ADR 0042): the pieces its work orders hold, those still
/// to give out, those with the contractors (and of them, back for rework and late), and those that
/// came back good and rejected. <c>Given = Accepted + Rejected + Out</c>.
/// </summary>
public sealed record PartProgressDetails(
    PartSummary Part,
    int Given,
    int Left,
    int Out,
    int Rework,
    int Late,
    int Accepted,
    int Rejected);

/// <summary>The order's model, with its active flag, so the page can mark one deactivated since.</summary>
public sealed record OrderModel(Guid Id, int Number, string Name, bool IsActive);

/// <summary>
/// The pieces of one size of the order, in the order of the model's sizes (ADR 0080);
/// <paramref name="Size"/> is null when the model had none as the line was made, and such a line comes
/// first.
/// </summary>
public sealed record ProductionOrderLineDetails(CatalogOptionSummary? Size, int Quantity);

/// <summary>Loads an order to change it, checks the sizes put on it, and answers it as the panel shows it.</summary>
internal static class ProductionOrderRecords
{
    /// <summary>The order with its lines, tracked, to be changed and saved.</summary>
    public static Task<ProductionOrder?> LoadAsync(IAppDbContext db, Guid id, CancellationToken cancellationToken) =>
        db.ProductionOrders
            .Include(order => order.Lines)
            .SingleOrDefaultAsync(order => order.Id == id, cancellationToken);

    /// <summary>
    /// Whether any work order was issued from the order and not cancelled. Not stored, so it can
    /// never disagree with the work orders (ADR 0034 point 8). A cancelled work order holds none of
    /// the order's pieces, so an order whose every work order is cancelled may have its pieces fixed
    /// again: a cancellation is mostly a mistake seen right after issuing (decided on the plan of
    /// 2.3b, ADR 0036). An order has a handful of work orders, so they are read whole and the
    /// Domain says which is cancelled.
    /// </summary>
    public static async Task<bool> IsStartedAsync(IAppDbContext db, Guid orderId, CancellationToken cancellationToken) =>
        IsStarted(await WorkOrdersAsync(db, orderId, cancellationToken));

    private static bool IsStarted(List<WorkOrder> workOrders) => workOrders.Exists(workOrder => !workOrder.IsCancelled);

    /// <summary>Every work order of the order, with its rows, read only: an order has a handful.</summary>
    private static Task<List<WorkOrder>> WorkOrdersAsync(IAppDbContext db, Guid orderId, CancellationToken cancellationToken) =>
        db.WorkOrders.AsNoTracking()
            .Include(workOrder => workOrder.Deliveries)
            .Where(workOrder => workOrder.ProductionOrderId == orderId)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The model's active flag, or null when there is no such model. Nothing new is made of a
    /// deactivated model (ADR 0023).
    /// </summary>
    public static Task<bool?> ProductIsActiveAsync(IAppDbContext db, Guid productId, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking()
            .Where(product => product.Id == productId)
            .Select(product => (bool?)product.IsActive)
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Sizes newly put on an order of this model, null for pieces that name none: each must be one of
    /// the model's sizes, and a model that has sizes asks for one on every new line (ADR 0080). A line
    /// already on the order is not given here, so one made before the model had any size stays.
    /// </summary>
    public static async Task<Result> CheckNewSizesAsync(
        IAppDbContext db,
        Guid productId,
        IReadOnlyCollection<Guid?> sizeIds,
        CancellationToken cancellationToken)
    {
        var modelSizes = await db.Products.AsNoTracking()
            .Where(product => product.Id == productId)
            .SelectMany(product => product.Sizes)
            .Select(size => size.Id)
            .ToListAsync(cancellationToken);

        if (sizeIds.Any(sizeId => sizeId is { } id && !modelSizes.Contains(id)))
        {
            return ProductionErrors.SizeNotFound;
        }

        return modelSizes.Count > 0 && sizeIds.Contains(null) ? ProductionErrors.SizeRequired : Result.Success();
    }

    /// <summary>
    /// The order as the panel shows it, with its progress; <paramref name="today"/> is the
    /// workshop's day, for the pieces on late work orders.
    /// </summary>
    public static async Task<ProductionOrderDetails> DetailsAsync(
        IAppDbContext db,
        ProductionOrder order,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking()
            .Include(p => p.Sizes)
            .SingleAsync(p => p.Id == order.ProductId, cancellationToken);

        // Sizes are never deleted, so every line's is there.
        var sizes = product.Sizes.ToDictionary(size => size.Id);
        var lines = order.Lines
            .Select(line => (Size: line.SizeId is { } sizeId ? sizes[sizeId] : null, line.Quantity))
            .OrderBy(line => line.Size?.Position ?? 0)
            .ThenBy(line => line.Size?.Id)
            .Select(line => new ProductionOrderLineDetails(
                line.Size is null ? null : new CatalogOptionSummary(line.Size.Id, line.Size.PersianName),
                line.Quantity))
            .ToList();

        // "Started" and the progress read the same work orders, so they cannot disagree.
        var workOrders = await WorkOrdersAsync(db, order.Id, cancellationToken);

        return new ProductionOrderDetails(
            order.Id,
            order.Number,
            order.Revision,
            order.Status,
            IsStarted(workOrders),
            new OrderModel(product.Id, product.Number, product.PersianName, product.IsActive),
            order.OpenedAt,
            order.ClosedAt,
            order.TotalQuantity,
            lines,
            await ProgressAsync(db, order, workOrders, today, cancellationToken));
    }

    /// <summary>
    /// The order's progress (ADR 0042), added up by the Domain from the model's parts and the
    /// order's work orders, each outside part with its kind of work as the model's page shows it.
    /// </summary>
    private static async Task<OrderProgressDetails> ProgressAsync(
        IAppDbContext db,
        ProductionOrder order,
        List<WorkOrder> workOrders,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var modelParts = await db.ProductParts.AsNoTracking()
            .Where(part => part.ProductId == order.ProductId)
            .ToListAsync(cancellationToken);

        var progress = OrderProgress.Of(order, modelParts, workOrders, today);

        var stageIds = progress.Parts.Select(each => each.Part.StageId).OfType<Guid>().Distinct().ToList();
        var stages = await db.Stages.AsNoTracking()
            .Where(stage => stageIds.Contains(stage.Id))
            .Select(stage => new StageSummary(stage.Id, stage.Name, stage.IsActive))
            .ToDictionaryAsync(stage => stage.Id, cancellationToken);

        // Every part listed is outside, so it names its stage; stages are never deleted.
        var parts = progress.Parts
            .Select(each => new PartProgressDetails(
                new PartSummary(each.Part.Id, each.Part.Name, each.Part.Place, stages[each.Part.StageId!.Value], each.Part.IsActive),
                each.Given,
                each.Left,
                each.Out,
                each.Rework,
                each.Late,
                each.Accepted,
                each.Rejected))
            .ToList();

        return new OrderProgressDetails(progress.Ordered, progress.Cut, progress.Sewn, progress.Ready, parts);
    }
}
