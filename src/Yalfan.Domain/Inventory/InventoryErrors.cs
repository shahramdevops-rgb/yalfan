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
}
