using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

/// <summary>
/// One bag of a production order and how many of it are to be made (ADR 0034). A bag is a
/// variant of the order's model: one fabric, one colour and, when the model has sizes, one size.
/// Reached only through its <see cref="ProductionOrder"/>, which keeps its rules.
/// </summary>
public sealed class ProductionOrderLine : Entity
{
    private ProductionOrderLine()
    {
    }

    internal ProductionOrderLine(Guid variantId, int quantity)
    {
        VariantId = variantId;
        Quantity = quantity;
    }

    /// <summary>The bag; never changes. Another bag is another line.</summary>
    public Guid VariantId { get; private init; }

    /// <summary>
    /// How many pieces of the bag the order asks for, more than zero. A whole number of pieces,
    /// so a plain integer and not a <see cref="Yalfan.Domain.Common.Quantity"/>, which is for materials.
    /// </summary>
    public int Quantity { get; private set; }

    internal void ChangeQuantity(int quantity) => Quantity = quantity;
}
