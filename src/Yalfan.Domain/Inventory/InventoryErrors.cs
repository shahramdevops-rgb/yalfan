using Yalfan.Domain.Common;

namespace Yalfan.Domain.Inventory;

public static class InventoryErrors
{
    public static readonly Error NameRequired = Error.Validation("inventory.name_required");

    public static readonly Error NameTooLong = Error.Validation("inventory.name_too_long");

    /// <summary>Another material, active or not, already has this name.</summary>
    public static readonly Error NameTaken = Error.Conflict("inventory.name_taken");

    public static readonly Error MaterialNotFound = Error.NotFound("inventory.material_not_found");

    /// <summary>No unit, or one that is not in <see cref="MaterialUnits.All"/>.</summary>
    public static readonly Error UnitUnknown = Error.Validation("inventory.unit_unknown");

    /// <summary>A low level of zero or less, or above <see cref="Material.MaxLowLevel"/>; none is sent as nothing.</summary>
    public static readonly Error LowLevelOutOfRange = Error.Validation("inventory.low_level_out_of_range");

    /// <summary>
    /// The unit of a material with a purchase or a count standing in it: «۵۰ متر» must not become «۵۰ طاقه» (ADR 0004).
    /// Once every row is taken back it can be changed.
    /// </summary>
    public static readonly Error UnitInUse = Error.Conflict("inventory.unit_in_use");

    /// <summary>A purchase of zero or less, or above <see cref="StockMovement.MaxAmount"/>.</summary>
    public static readonly Error AmountOutOfRange = Error.Validation("inventory.amount_out_of_range");

    /// <summary>A count below zero, or above <see cref="StockMovement.MaxAmount"/>; zero is an empty shelf.</summary>
    public static readonly Error CountOutOfRange = Error.Validation("inventory.count_out_of_range");

    /// <summary>The day a purchase came is today or before: what has not come is not in the stock.</summary>
    public static readonly Error ReceivedOnFuture = Error.Validation("inventory.received_on_future");

    /// <summary>More than <see cref="StockMovement.ReceivedMaxDaysBack"/> days ago: a mistyped year.</summary>
    public static readonly Error ReceivedOnTooOld = Error.Validation("inventory.received_on_too_old");

    /// <summary>
    /// A purchase of the last count's own day that does not say whether it was on the shelf at that count
    /// (<see cref="MaterialStock.AsksIfOnShelf"/>): guessed, it would be counted twice or not at all.
    /// </summary>
    public static readonly Error OnShelfUnanswered = Error.Validation("inventory.on_shelf_unanswered");

    /// <summary>
    /// Another row was written, or the unit changed, since the page was loaded (Q.13): a record holding counts refuses a
    /// save from a stale page. The page loads the stock again.
    /// </summary>
    public static readonly Error StockChanged = Error.Conflict("inventory.stock_changed");

    /// <summary>The row to take back is not in this material's stock.</summary>
    public static readonly Error MovementNotFound = Error.NotFound("inventory.movement_not_found");

    /// <summary>The row is taken back already, or itself takes one back; it is made again instead.</summary>
    public static readonly Error MovementReversed = Error.Conflict("inventory.movement_reversed");

    /// <summary>A row is taken back with why, or it says nothing later.</summary>
    public static readonly Error ReasonRequired = Error.Validation("inventory.reason_required");

    public static readonly Error ReasonTooLong = Error.Validation("inventory.reason_too_long");
}
