using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// A group of models in the store and in reports, such as backpacks. One level for now, at most one per model
/// (decided 1405/09/01): a parent level is one column later, when the store needs it.
/// Its Persian name is unique, so the operator cannot enter the same one twice.
/// </summary>
public sealed class Category : Entity
{
    public const int NameMaxLength = 50;

    private readonly List<NameTranslation> _names = [];

    private Category()
    {
    }

    /// <summary>
    /// What names the group in the store's addresses (ADR 0090): given once, never changed and never given to another,
    /// so an address sent to someone opens the same group whatever it is called since. From a sequence, 1, 2, ….
    /// </summary>
    public int Number { get; private set; }

    public IReadOnlyCollection<NameTranslation> Names => _names.AsReadOnly();

    /// <summary>
    /// An inactive item is left out of the pickers for new work; what already points at it keeps
    /// it (ADR 0022). There is no delete: models point at it.
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>The name the panel shows.</summary>
    public string PersianName => CatalogText.PersianOf(_names);

    /// <summary>The word before <see cref="Number"/> in the store's addresses, or null until it has an English name.</summary>
    public string? AddressWord => Catalog.AddressWord.From(NameIn(Locale.En));

    public static Result<Category> Create(int number, string? name)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);

        var persian = CatalogText.PersianName(name, NameMaxLength);
        if (persian.IsFailure)
        {
            return persian.Error;
        }

        var category = new Category { Number = number, IsActive = true };
        category._names.Add(new NameTranslation(Locale.Fa, persian.Value));
        return category;
    }

    public Result Rename(string? name) => CatalogText.Rename(_names, name, NameMaxLength);

    /// <summary>Its name on the store's Arabic or English pages, or null while they show the Persian (ADR 0084).</summary>
    public string? NameIn(Locale locale) => CatalogText.NameIn(_names, locale);

    /// <summary>Types that name, or takes it off when empty; the Persian one is <see cref="Rename"/>'s.</summary>
    public Result Translate(Locale locale, string? name) => CatalogText.Translate(_names, locale, name, NameMaxLength);

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
