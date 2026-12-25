using Yalfan.Domain.Common;

namespace Yalfan.Domain.Inventory;

/// <summary>
/// Something the workshop buys and uses up to make its bags: cloth, lining, a zip, a zip slider, a piece of
/// hardware, the label, thread, needles (task 6.1, ADR 0004). One shared list. Apart from the catalog's
/// <c>Fabric</c>, which is a word on a bag of the store and is never counted.
/// <para>
/// The name is a single Persian column, as a stage's is, because a material is seen only in the panel (ADR 0006
/// covers catalog text only). It is unique, so the same thing is not counted in two rows. It names no colour of its
/// own: the workshop does not follow colours (the developer, 1405/10/05), and one that matters is typed in the name.
/// </para>
/// </summary>
public sealed class Material : Entity
{
    public const int NameMaxLength = 100;

    /// <summary>More than the workshop holds of anything; it stops a slip of the finger, not a purchase.</summary>
    public const decimal MaxLowLevel = 1_000_000;

    private Material()
    {
    }

    public string Name { get; private set; } = null!;

    /// <summary>What it is counted in, one of <see cref="MaterialUnits.All"/>.</summary>
    public Unit Unit { get; private set; } = null!;

    /// <summary>
    /// The amount in <see cref="Unit"/> below which the panel says it is running out; null for a material nobody
    /// needs to be told about.
    /// </summary>
    public decimal? LowLevel { get; private set; }

    /// <summary>
    /// An inactive material is left out of the pickers for new work; what already points at it keeps it (ADR 0022).
    /// There is no delete: the stock's movements will point at it.
    /// </summary>
    public bool IsActive { get; private set; }

    public static Result<Material> Create(string? name, string? unit, decimal? lowLevel)
    {
        var material = new Material { IsActive = true };
        var described = material.Describe(name, unit, lowLevel);

        return described.IsFailure ? described.Error : material;
    }

    /// <summary>
    /// Changes the three together, because the low level is read in the unit: 2.5 metres is a level, 2.5 pieces is not.
    /// </summary>
    public Result Describe(string? name, string? unit, decimal? lowLevel)
    {
        var normalized = NormalizeName(name);
        if (normalized.Length == 0)
        {
            return InventoryErrors.NameRequired;
        }

        if (normalized.Length > NameMaxLength)
        {
            return InventoryErrors.NameTooLong;
        }

        if (MaterialUnits.Find(unit) is not { } known)
        {
            return InventoryErrors.UnitUnknown;
        }

        var level = CheckLowLevel(lowLevel, known);
        if (level.IsFailure)
        {
            return level;
        }

        Name = normalized;
        Unit = known;
        LowLevel = lowLevel;
        return Result.Success();
    }

    /// <summary>
    /// A name as it is stored, compared and searched: as every Persian name, and its digits in Persian, because a
    /// material is told apart by them and «زیپ نمرهٔ 5» and «زیپ نمرهٔ ۵» are one zip.
    /// </summary>
    public static string NormalizeName(string? name) =>
        string.Concat(PersianText.Normalize(name).Select(c => c switch
        {
            >= '0' and <= '9' => (char)(c - '0' + '۰'),
            >= '٠' and <= '٩' => (char)(c - '٠' + '۰'),
            _ => c,
        }));

    /// <summary>Whether a low level can be used with the unit; none always can.</summary>
    public static Result CheckLowLevel(decimal? lowLevel, Unit unit)
    {
        if (lowLevel is not { } level)
        {
            return Result.Success();
        }

        if (level is <= 0 or > MaxLowLevel)
        {
            return InventoryErrors.LowLevelOutOfRange;
        }

        var quantity = Quantity.Create(level, unit);
        return quantity.IsFailure ? quantity.Error : Result.Success();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
