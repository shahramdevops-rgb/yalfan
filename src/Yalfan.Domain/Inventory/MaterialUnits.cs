using Yalfan.Domain.Common;

namespace Yalfan.Domain.Inventory;

/// <summary>
/// What the workshop counts its materials in (task 6.1, ADR 0004). A fixed list and not one the operator types:
/// how finely a unit is divided decides which numbers are accepted, and «متر» typed two ways would be two units.
/// A material is counted in one of them, the one it is easiest to count on the shelf in, so cloth may be in metres
/// or in rolls, a zip in metres or in pieces.
/// </summary>
public static class MaterialUnits
{
    public static readonly Unit Metre = Define("metre", 2);

    /// <summary>A roll of cloth, «طاقه». Half a roll is said and counted, so it takes one decimal place.</summary>
    public static readonly Unit Roll = Define("roll", 1);

    public static readonly Unit Kilogram = Define("kilogram", 3);

    /// <summary>A packet or a box as it was bought, «بسته».</summary>
    public static readonly Unit Pack = Define("pack", 0);

    /// <summary>A spool of thread, «دوک».</summary>
    public static readonly Unit Spool = Define("spool", 0);

    /// <summary>In the order the panel offers them.</summary>
    public static readonly IReadOnlyList<Unit> All = [Unit.Piece, Metre, Roll, Kilogram, Pack, Spool];

    /// <summary>The unit of a code, or null when the workshop has none of that code.</summary>
    public static Unit? Find(string? code) => All.FirstOrDefault(unit => unit.Code == code);

    private static Unit Define(string code, int decimalPlaces) => Unit.Create(code, decimalPlaces).Value;
}
