using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// How large a finished bag is, in whole centimetres, as the store tells its buyers (task 11.5b, ADR
/// 0081): its width, height and depth, and how long its strap is. Each may be missing, not known yet or
/// not there at all, since a flat bag has no depth and a hand bag no strap; production reads none of them.
/// </summary>
public sealed record BagMeasures
{
    /// <summary>More than any bag or strap: 400 is 40 with a zero too many.</summary>
    public const int MaxCentimetres = 300;

    /// <summary>A bag nobody has measured yet.</summary>
    public static readonly BagMeasures None = new(null, null, null, null);

    private BagMeasures(int? width, int? height, int? depth, int? strap)
    {
        Width = width;
        Height = height;
        Depth = depth;
        Strap = strap;
    }

    public int? Width { get; }

    public int? Height { get; }

    public int? Depth { get; }

    public int? Strap { get; }

    public static Result<BagMeasures> Create(int? width, int? height, int? depth, int? strap) =>
        new[] { width, height, depth, strap }.Any(measure => measure is < 1 or > MaxCentimetres)
            ? CatalogErrors.MeasureOutOfRange
            : new BagMeasures(width, height, depth, strap);
}
