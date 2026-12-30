using Yalfan.Domain.Common;

namespace Yalfan.Domain.Sales;

/// <summary>
/// A bag as it is sold when the order is left: which one, in which size, by the names and at the price the store then has.
/// </summary>
public sealed record SoldBag(
    Guid PatternId, Guid? SizeId, int ModelNumber, int PatternNumber, string ModelName, string? SizeName, Money UnitPrice, int Count);

/// <summary>
/// One bag of an order and how many of it (task 12.2, ADR 0100). Its price, its code and its names are copied when the order is
/// left and never change after (the database refuses it): a new price list, or a model given another name, changes no order.
/// </summary>
public sealed class SalesOrderLine : Entity
{
    private SalesOrderLine()
    {
    }

    internal SalesOrderLine(int position, SoldBag bag)
    {
        Position = position;
        PatternId = bag.PatternId;
        SizeId = bag.SizeId;
        ModelNumber = bag.ModelNumber;
        PatternNumber = bag.PatternNumber;
        ModelName = bag.ModelName;
        SizeName = bag.SizeName;
        UnitPrice = bag.UnitPrice;
        Count = bag.Count;
    }

    /// <summary>Its place in the order, from 1, as in the buyer's cart.</summary>
    public int Position { get; private init; }

    /// <summary>The bag of the store, for its photo.</summary>
    public Guid PatternId { get; private init; }

    /// <summary>Null for a model with no sizes.</summary>
    public Guid? SizeId { get; private init; }

    /// <summary>With <see cref="PatternNumber"/> its code, «۱۰۹-۲».</summary>
    public int ModelNumber { get; private init; }

    public int PatternNumber { get; private init; }

    public string ModelName { get; private init; } = null!;

    public string? SizeName { get; private init; }

    public Money UnitPrice { get; private init; } = null!;

    public int Count { get; private init; }

    public Money Amount => UnitPrice * Count;
}
