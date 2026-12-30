using Yalfan.Domain.Common;

namespace Yalfan.Domain.Sales;

/// <summary>Where an order comes from. One model of an order for all of them (docs/ARCHITECTURE.md 7.4); the panel's own come in 8.2.</summary>
public enum SalesChannel
{
    /// <summary>A buyer at the store, for himself or as a gift.</summary>
    StoreRetail,
}

/// <summary>Where an order stands, as the workshop moves it on (the developer, 1405/10/08); the moves are 12.2e's.</summary>
public enum SalesOrderStatus
{
    /// <summary>Left by the buyer; the workshop has not spoken with him yet.</summary>
    New,

    /// <summary>Paid for, or as good as: it is made ready.</summary>
    Confirmed,

    Sent,

    Cancelled,
}

/// <summary>
/// An order to buy bags (task 12.2, ADR 0100), for now those left at the store. Every price, the cost of the post and the
/// address are copied onto it as it is left, so a price or an address changed later changes no order there is; what it comes to is
/// always added up, never kept. It holds no bag back: what is in stock is not known until finished bags are counted (6.6).
/// </summary>
public sealed class SalesOrder : Entity
{
    /// <summary>
    /// The first order number. Not 1, as production's orders have: the office reads both, and a number of four digits is
    /// never taken for one of theirs; and a buyer does not think himself the store's first.
    /// </summary>
    public const int FirstNumber = 1001;

    /// <summary>The most different bags in an order, and the most of one: as many as a cart holds (ADR 0098).</summary>
    public const int MaxLines = 30;

    public const int MaxOfOne = 99;

    /// <summary>How many orders one customer leaves in a day: more than anybody buys, and few enough to be read when somebody plays.</summary>
    public const int MaxPerDay = 10;

    private readonly List<SalesOrderLine> _lines = [];

    private SalesOrder()
    {
    }

    /// <summary>The number people say (1001, 1002, …); unique, never changes.</summary>
    public int Number { get; private init; }

    public SalesChannel Channel { get; private init; }

    /// <summary>Whose it is: he alone reads it at the store. His mobile is read from him, not copied.</summary>
    public Guid CustomerId { get; private init; }

    /// <summary>
    /// The form it was sent by. The same form sent twice, a button pressed again on a slow line, is the same order: the
    /// database takes one of each customer.
    /// </summary>
    public Guid FormKey { get; private init; }

    public SalesOrderStatus Status { get; private set; }

    public DateTimeOffset PlacedAt { get; private init; }

    public string BuyerName { get; private set; } = null!;

    /// <summary>With his mobile, when somebody else takes it; the workshop still calls the buyer.</summary>
    public string? ReceiverName { get; private set; }

    public MobileNumber? ReceiverMobile { get; private set; }

    public string City { get; private set; } = null!;

    public string Address { get; private set; } = null!;

    public string HouseNumber { get; private set; } = null!;

    public string? Unit { get; private set; }

    public string? PostalCode { get; private set; }

    public bool IsGift { get; private init; }

    public string? GiftMessage { get; private set; }

    public DeliveryMethod Method { get; private init; }

    /// <summary>What the post cost him, nothing when it was free; null when whoever takes the parcel pays for the sending.</summary>
    public Money? PostCost { get; private init; }

    public IReadOnlyList<SalesOrderLine> Lines => _lines.OrderBy(line => line.Position).ToList();

    public Money BagsTotal => _lines.Aggregate(Money.Zero(Currency.Irr), (sum, line) => sum + line.Amount);

    /// <summary>What he pays the workshop: the bags, and the post when it is by post.</summary>
    public Money Total => PostCost is null ? BagsTotal : BagsTotal + PostCost;

    /// <summary>
    /// Whether it was left for this same person, address and way of sending. A form sent again after its answer was lost may have been
    /// put right in between, and the order there is does not have that.
    /// </summary>
    public bool WasLeftFor(OrderDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        return (BuyerName, ReceiverName, ReceiverMobile, IsGift, GiftMessage, Method)
                == (delivery.BuyerName, delivery.ReceiverName, delivery.ReceiverMobile, delivery.IsGift, delivery.GiftMessage, delivery.Method)
            && (City, Address, HouseNumber, Unit, PostalCode)
                == (delivery.City, delivery.Address, delivery.HouseNumber, delivery.Unit, delivery.PostalCode);
    }

    /// <summary>
    /// An order left at the store. The caller has read each bag as the store sells it now, since those are other rows, and
    /// <paramref name="post"/> as it is now.
    /// </summary>
    public static SalesOrder Place(
        int number,
        Guid customerId,
        Guid formKey,
        IReadOnlyList<SoldBag> bags,
        OrderDelivery delivery,
        PostCharge post,
        DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, FirstNumber);
        ArgumentNullException.ThrowIfNull(bags);
        ArgumentNullException.ThrowIfNull(delivery);
        ArgumentNullException.ThrowIfNull(post);

        // The use case has asked all of this of what came in; here a bug would leave an order nobody can read.
        ArgumentOutOfRangeException.ThrowIfZero(bags.Count, nameof(bags));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bags.Count, MaxLines, nameof(bags));
        if (bags.Any(bag => bag.Count is < 1 or > MaxOfOne || !bag.UnitPrice.IsPositive || bag.UnitPrice.Currency != Currency.Irr))
        {
            throw new ArgumentException("A bag is sold for a price in Rial, one of it at least.", nameof(bags));
        }

        if (bags.DistinctBy(bag => (bag.PatternId, bag.SizeId)).Count() != bags.Count)
        {
            throw new ArgumentException("A bag in a size stands once in an order.", nameof(bags));
        }

        var total = bags.Aggregate(Money.Zero(Currency.Irr), (sum, bag) => sum + (bag.UnitPrice * bag.Count));
        var order = new SalesOrder
        {
            Number = number,
            Channel = SalesChannel.StoreRetail,
            CustomerId = customerId,
            FormKey = formKey,
            Status = SalesOrderStatus.New,
            PlacedAt = now,
            BuyerName = delivery.BuyerName,
            ReceiverName = delivery.ReceiverName,
            ReceiverMobile = delivery.ReceiverMobile,
            City = delivery.City,
            Address = delivery.Address,
            HouseNumber = delivery.HouseNumber,
            Unit = delivery.Unit,
            PostalCode = delivery.PostalCode,
            IsGift = delivery.IsGift,
            GiftMessage = delivery.GiftMessage,
            Method = delivery.Method,
            PostCost = delivery.Method == DeliveryMethod.Post ? post.For(total) : null,
        };
        foreach (var bag in bags)
        {
            order._lines.Add(new SalesOrderLine(order._lines.Count + 1, bag));
        }

        return order;
    }
}
