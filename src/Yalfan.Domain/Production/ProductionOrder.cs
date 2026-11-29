using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

/// <summary>One bag asked for when an order is opened or changed: the variant and how many.</summary>
public sealed record OrderedBag(Guid VariantId, int Quantity);

/// <summary>
/// An order to make one model in some of its bags, each with its own number of pieces, by an
/// optional due date (ADR 0034). Work orders give its outside parts to contractors (task 2.2); the
/// order itself holds only what is to be made.
/// <para>
/// It holds counts, so a save from a stale page is refused (Q.13): every change names the
/// <see cref="Revision"/> it was made on, and is refused when the order has moved on since. The
/// revision is the order's own, raised by every change, so a change of the lines alone moves it
/// too; the database checks it again on the save, for two saves at the same moment.
/// </para>
/// <para>
/// The rules that need other rows (the bags are the model's and may be used) are the caller's,
/// as for a model's parts: the order keeps only the variants' ids.
/// </para>
/// </summary>
public sealed class ProductionOrder : Entity
{
    /// <summary>
    /// The first order number. From 1, as on the prototype the owner chose from (1405/09/08): the
    /// number is always written after the word «سفارش», so it does not read as a quantity.
    /// </summary>
    public const int FirstNumber = 1;

    /// <summary>More pieces of one bag than any order asks for; stops a runaway request, not the workshop.</summary>
    public const int MaxQuantity = 100_000;

    /// <summary>More bags than any model has; stops a runaway request, not the workshop.</summary>
    public const int MaxLines = 500;

    private readonly List<ProductionOrderLine> _lines = [];

    private ProductionOrder()
    {
    }

    private ProductionOrder(int number, Guid productId, DateOnly? dueOn, DateTimeOffset openedAt)
    {
        Number = number;
        ProductId = productId;
        DueOn = dueOn;
        Status = ProductionOrderStatus.Open;
        Revision = 1;
        OpenedAt = openedAt;
    }

    /// <summary>The order number people read and write (1, 2, …); unique, never changes.</summary>
    public int Number { get; private init; }

    /// <summary>
    /// The model; never changes, because every line is one of its bags. An order opened for the
    /// wrong model is closed and another one opened.
    /// </summary>
    public Guid ProductId { get; private init; }

    /// <summary>
    /// The workshop's day by which the order should be made, or none: an order for the workshop's
    /// own stock may have no real deadline, and a made-up one would make the late list lie
    /// (decided 1405/09/08). The panel types it as a number of days from today (ADR 0034).
    /// </summary>
    public DateOnly? DueOn { get; private set; }

    public ProductionOrderStatus Status { get; private set; }

    /// <summary>
    /// The order's version, from 1, raised by every save that changes it. A change sends back the
    /// revision its page was showing (ADR 0034).
    /// </summary>
    public int Revision { get; private set; }

    public DateTimeOffset OpenedAt { get; private init; }

    /// <summary>When it was last closed; empty while open.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    public IReadOnlyCollection<ProductionOrderLine> Lines => _lines.AsReadOnly();

    public int TotalQuantity => _lines.Sum(line => line.Quantity);

    public bool IsOpen => Status == ProductionOrderStatus.Open;

    /// <summary>
    /// A new order. The caller checks that the model is active and that every bag is one of its
    /// usable bags, because those are other rows.
    /// </summary>
    public static Result<ProductionOrder> Open(
        int number,
        Guid productId,
        IReadOnlyCollection<OrderedBag> bags,
        DateOnly? dueOn,
        DateOnly today,
        DateTimeOffset openedAt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, FirstNumber);
        if (productId == Guid.Empty)
        {
            throw new ArgumentException("An order is for a model.", nameof(productId));
        }

        var checkedBags = CheckBags(bags);
        if (checkedBags.IsFailure)
        {
            return checkedBags.Error;
        }

        if (dueOn < today)
        {
            return ProductionErrors.DueDatePast;
        }

        var order = new ProductionOrder(number, productId, dueOn, openedAt);
        foreach (var bag in bags)
        {
            order._lines.Add(new ProductionOrderLine(bag.VariantId, bag.Quantity));
        }

        return order;
    }

    /// <summary>
    /// The bags, their numbers and the due date, as saved from the order's page: the whole list,
    /// so a bag left out is taken off the order. A bag kept keeps its line, so the audit shows
    /// only a changed number. Refused on a closed order. A due date that is not changed may have
    /// passed; a new one may not. The caller checks the bags that are new to the order.
    /// <para>
    /// Once <paramref name="started"/> (any work order issued from it, read by the caller from the
    /// work orders, never stored), only the due date may change: the pieces given out were counted
    /// against these bags, while a moved deadline changes no count (ADR 0034, ADR 0003).
    /// </para>
    /// </summary>
    public Result Change(int revision, IReadOnlyCollection<OrderedBag> bags, DateOnly? dueOn, DateOnly today, bool started)
    {
        var current = CheckRevision(revision);
        if (current.IsFailure)
        {
            return current;
        }

        if (!IsOpen)
        {
            return ProductionErrors.OrderClosed;
        }

        var checkedBags = CheckBags(bags);
        if (checkedBags.IsFailure)
        {
            return checkedBags;
        }

        if (started && !HasTheseBags(bags))
        {
            return ProductionErrors.OrderStarted;
        }

        if (dueOn != DueOn && dueOn < today)
        {
            return ProductionErrors.DueDatePast;
        }

        var changed = _lines.RemoveAll(line => bags.All(bag => bag.VariantId != line.VariantId)) > 0;

        foreach (var bag in bags)
        {
            var line = _lines.SingleOrDefault(l => l.VariantId == bag.VariantId);
            if (line is null)
            {
                _lines.Add(new ProductionOrderLine(bag.VariantId, bag.Quantity));
                changed = true;
            }
            else if (line.Quantity != bag.Quantity)
            {
                line.ChangeQuantity(bag.Quantity);
                changed = true;
            }
        }

        if (dueOn != DueOn)
        {
            DueOn = dueOn;
            changed = true;
        }

        // A save that changes nothing leaves the revision, so another open page is not made stale.
        if (changed)
        {
            Revision++;
        }

        return Result.Success();
    }

    /// <summary>
    /// Closes the order: finished, or given up. Nothing more is changed on it or given out from it
    /// (task 2.2). Closing a closed order changes nothing.
    /// </summary>
    public Result Close(int revision, DateTimeOffset closedAt)
    {
        var current = CheckRevision(revision);
        if (current.IsFailure || !IsOpen)
        {
            return current;
        }

        Status = ProductionOrderStatus.Closed;
        ClosedAt = closedAt;
        Revision++;
        return Result.Success();
    }

    /// <summary>
    /// Opens a closed order again, when it was closed by mistake: undone by the same staff user who
    /// closed it, so closing needs no question first (ADR 0030). Opening an open order changes nothing.
    /// </summary>
    public Result Reopen(int revision)
    {
        var current = CheckRevision(revision);
        if (current.IsFailure || IsOpen)
        {
            return current;
        }

        Status = ProductionOrderStatus.Open;
        ClosedAt = null;
        Revision++;
        return Result.Success();
    }

    /// <summary>
    /// The pieces of <paramref name="part"/> still to be given out from this order: all its
    /// pieces, less those on the work orders already issued for that part. Every part of a bag is
    /// sewn on every piece, so each part has the order's whole count to give out.
    /// <paramref name="issued"/> are every work order of this order for that part.
    /// </summary>
    public int PiecesLeft(ProductPart part, IReadOnlyCollection<WorkOrder> issued)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(issued);

        if (issued.Any(workOrder => workOrder.ProductionOrderId != Id || workOrder.PartId != part.Id))
        {
            throw new ArgumentException("The work orders given are not all of this order and part.", nameof(issued));
        }

        return TotalQuantity - issued.Sum(workOrder => workOrder.Quantity);
    }

    /// <summary>
    /// Gives one outside part of this order to a contractor (ADR 0003): <paramref name="quantity"/>
    /// pieces, due back on <paramref name="dueOn"/>, at the rate copied onto the work order.
    /// <para>
    /// <paramref name="issued"/> are every work order of this order for the part, to count the
    /// pieces left. <paramref name="modelRate"/> is the part's rate in force on
    /// <paramref name="today"/>, or null when it has none: an outside part with no rate refuses
    /// the work order (decided 1405/09/08), because the rate is copied on the day of issue. The
    /// caller checks the contractor (that he exists, is active and does the part's kind of work),
    /// because he is a row of another module.
    /// </para>
    /// <para>
    /// Issuing raises the order's revision: the rules that span the order and its work orders (no
    /// more pieces given out than ordered, a started order's bags unchanged) are kept by the
    /// order's row, so two issues, or an issue and a change of the bags, at the same moment do not
    /// both pass (ADR 0003).
    /// </para>
    /// </summary>
    public Result<WorkOrder> IssueWork(
        int number,
        ProductPart part,
        IReadOnlyCollection<WorkOrder> issued,
        PieceRate? modelRate,
        Guid contractorId,
        int quantity,
        AgreedRate rate,
        DateOnly dueOn,
        DateOnly today,
        DateTimeOffset issuedAt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, WorkOrder.FirstNumber);
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(rate);
        ArgumentNullException.ThrowIfNull(rate.Amount);
        if (contractorId == Guid.Empty)
        {
            throw new ArgumentException("A work order is given to a contractor.", nameof(contractorId));
        }

        // The use case builds the amount from Rial; another currency is a bug, not a user mistake.
        if (rate.Amount.Currency != Currency.Irr || !Enum.IsDefined(rate.Kind))
        {
            throw new ArgumentException("A work order is paid in Rial, at the model's rate or another one (ADR 0002).", nameof(rate));
        }

        if (modelRate is not null && (modelRate.PartId != part.Id || modelRate.StartsOn > today))
        {
            throw new ArgumentException("The model's rate given is not the part's rate in force today.", nameof(modelRate));
        }

        if (!IsOpen)
        {
            return ProductionErrors.OrderClosed;
        }

        if (part.ProductId != ProductId)
        {
            return ProductionErrors.PartNotFound;
        }

        if (part.Place != PartPlace.Outside)
        {
            return ProductionErrors.PartInside;
        }

        if (!part.IsActive)
        {
            return ProductionErrors.PartInactive;
        }

        if (modelRate is null)
        {
            return ProductionErrors.PartRateMissing;
        }

        if (quantity < 1)
        {
            return ProductionErrors.WorkQuantityInvalid;
        }

        if (quantity > PiecesLeft(part, issued))
        {
            return ProductionErrors.QuantityOverRemaining;
        }

        if (dueOn < today)
        {
            return ProductionErrors.DueDatePast;
        }

        // The model's rate as the page showed it: one changed since is shown again, never paid
        // unseen (Q.13). Another rate is any amount above zero, for this work order only.
        if (rate.Kind == RateKind.Model && rate.Amount != modelRate.Amount)
        {
            return ProductionErrors.RateChanged;
        }

        if (!rate.Amount.IsPositive)
        {
            return ProductionErrors.RateNotPositive;
        }

        Revision++;
        return new WorkOrder(number, Id, part.Id, contractorId, quantity, rate.Amount, modelRate.Amount, issuedAt, dueOn);
    }

    /// <summary>The page that sent the change was showing this revision, or the change is refused.</summary>
    private Result CheckRevision(int revision) =>
        revision == Revision ? Result.Success() : ProductionErrors.OrderChanged;

    /// <summary>The same bags as the order's lines, each with the same number of pieces.</summary>
    private bool HasTheseBags(IReadOnlyCollection<OrderedBag> bags) =>
        bags.Count == _lines.Count
        && bags.All(bag => _lines.Any(line => line.VariantId == bag.VariantId && line.Quantity == bag.Quantity));

    /// <summary>At least one bag, each once, each with a number of pieces in range.</summary>
    private static Result CheckBags(IReadOnlyCollection<OrderedBag> bags)
    {
        ArgumentNullException.ThrowIfNull(bags);

        if (bags.Count > MaxLines)
        {
            throw new ArgumentOutOfRangeException(nameof(bags), $"An order has at most {MaxLines} bags.");
        }

        if (bags.Count == 0)
        {
            return ProductionErrors.OrderBagsRequired;
        }

        if (bags.Any(bag => bag.VariantId == Guid.Empty))
        {
            throw new ArgumentException("A bag is a variant.", nameof(bags));
        }

        if (bags.Any(bag => bag.Quantity is < 1 or > MaxQuantity))
        {
            return ProductionErrors.OrderQuantityInvalid;
        }

        if (bags.Select(bag => bag.VariantId).Distinct().Count() != bags.Count)
        {
            return ProductionErrors.OrderBagDuplicate;
        }

        return Result.Success();
    }
}
