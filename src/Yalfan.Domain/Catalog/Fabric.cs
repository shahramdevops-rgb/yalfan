using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// A kind of fabric a bag can be sewn in. One model can be sewn in several fabrics, so the
/// fabric belongs to a bag of the store (<see cref="ProductPattern"/>), not to the model (decided
/// 1405/09/01, ADR 0070).
/// Its Persian name is unique, so the operator cannot enter the same one twice.
/// </summary>
public sealed class Fabric : Entity
{
    public const int NameMaxLength = 50;

    private readonly List<NameTranslation> _names = [];

    private Fabric()
    {
    }

    public IReadOnlyCollection<NameTranslation> Names => _names.AsReadOnly();

    /// <summary>
    /// An inactive item is left out of the pickers for new work; what already points at it keeps
    /// it (ADR 0022). There is no delete: the store's bags point at it.
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>The name the panel shows.</summary>
    public string PersianName => CatalogText.PersianOf(_names);

    public static Result<Fabric> Create(string? name)
    {
        var persian = CatalogText.PersianName(name, NameMaxLength);
        if (persian.IsFailure)
        {
            return persian.Error;
        }

        var fabric = new Fabric { IsActive = true };
        fabric._names.Add(new NameTranslation(Locale.Fa, persian.Value));
        return fabric;
    }

    public Result Rename(string? name) => CatalogText.Rename(_names, name, NameMaxLength);

    /// <summary>Its name on the store's Arabic or English pages, or null while they show the Persian (ADR 0084).</summary>
    public string? NameIn(Locale locale) => CatalogText.NameIn(_names, locale);

    /// <summary>Types that name, or takes it off when empty; the Persian one is <see cref="Rename"/>'s.</summary>
    public Result Translate(Locale locale, string? name) => CatalogText.Translate(_names, locale, name, NameMaxLength);

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
