using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

/// <summary>
/// How many pieces of one size a production order asks for (ADR 0080), or of the model as it is when
/// it has no sizes. Neither a fabric nor a colour: the workshop decides them on the floor, and a work
/// order never told them apart. Reached only through its <see cref="ProductionOrder"/>, which keeps
/// its rules.
/// </summary>
public sealed class ProductionOrderLine : Entity
{
    private ProductionOrderLine()
    {
    }

    internal ProductionOrderLine(Guid? sizeId, int quantity)
    {
        SizeId = sizeId;
        Quantity = quantity;
    }

    /// <summary>
    /// The model's size, or null when it had none as the line was made. Never changes: another size is
    /// another line.
    /// </summary>
    public Guid? SizeId { get; private init; }

    /// <summary>
    /// How many pieces the order asks for, more than zero. A whole number of pieces, so a plain
    /// integer and not a <see cref="Yalfan.Domain.Common.Quantity"/>, which is for materials.
    /// </summary>
    public int Quantity { get; private set; }

    internal void ChangeQuantity(int quantity) => Quantity = quantity;
}
