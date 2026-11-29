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
    /// </summary>
    public Result Change(int revision, IReadOnlyCollection<OrderedBag> bags, DateOnly? dueOn, DateOnly today)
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

    /// <summary>The page that sent the change was showing this revision, or the change is refused.</summary>
    private Result CheckRevision(int revision) =>
        revision == Revision ? Result.Success() : ProductionErrors.OrderChanged;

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
