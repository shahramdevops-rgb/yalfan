using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// What is drawn on a bag's cloth, «پلنگی» or «گلیم»: a word a buyer finds a bag by in the store and nothing more
/// (the developer, 1405/09/28: «این ها فقط برای سرچ کردن هستش»; task 11.5d, ADR 0085). Production never asks for
/// it. Apart from <see cref="Fabric"/>, which is what the cloth is, suede or linen: the same print comes on both.
/// One shared list, so a print is never spelled two ways; its Persian name is unique.
/// </summary>
public sealed class Print : Entity
{
    public const int NameMaxLength = 50;

    private readonly List<NameTranslation> _names = [];

    private Print()
    {
    }

    /// <summary>
    /// What names the print in the store's addresses (ADR 0090): given once, never changed and never given to another,
    /// so an address sent to someone opens the same print whatever it is called since. From a sequence, 1, 2, ….
    /// </summary>
    public int Number { get; private set; }

    public IReadOnlyCollection<NameTranslation> Names => _names.AsReadOnly();

    /// <summary>
    /// An inactive print is left out of the pickers and of the store, whose bags keep it and are found by it
    /// again once it is back on, as a group is (ADR 0085). There is no delete: the store's bags point at it.
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>The name the panel shows.</summary>
    public string PersianName => CatalogText.PersianOf(_names);

    /// <summary>The word before <see cref="Number"/> in the store's addresses, or null until it has an English name.</summary>
    public string? AddressWord => Catalog.AddressWord.From(NameIn(Locale.En));

    public static Result<Print> Create(int number, string? name)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);

        var persian = CatalogText.PersianName(name, NameMaxLength);
        if (persian.IsFailure)
        {
            return persian.Error;
        }

        var print = new Print { Number = number, IsActive = true };
        print._names.Add(new NameTranslation(Locale.Fa, persian.Value));
        return print;
    }

    public Result Rename(string? name) => CatalogText.Rename(_names, name, NameMaxLength);

    /// <summary>Its name on the store's Arabic or English pages, or null while they show the Persian (ADR 0084).</summary>
    public string? NameIn(Locale locale) => CatalogText.NameIn(_names, locale);

    /// <summary>Types that name, or takes it off when empty; the Persian one is <see cref="Rename"/>'s.</summary>
    public Result Translate(Locale locale, string? name) => CatalogText.Translate(_names, locale, name, NameMaxLength);

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
