using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// A bag model: the design that is sewn, in one size or in several (<see cref="Sizes"/>). Which fabric
/// and colour a bag is made in is not kept here: production does not ask (ADR 0080, ADR 0082), and the
/// store's bags come from their photos (<see cref="ProductPattern"/>). The workshop has no model codes,
/// so the system numbers each model (decided 1405/09/01); the number is written on work orders next to
/// the name.
/// </summary>
public sealed class Product : Entity
{
    /// <summary>
    /// The first model number. Three digits from the start, because a one-digit number on a work
    /// order reads like a quantity (decided 1405/09/01).
    /// </summary>
    public const int FirstNumber = 101;

    public const int NameMaxLength = 100;

    public const int DescriptionMaxLength = 1000;

    public const int MaxSizes = 20;

    /// <summary>A price is typed in the panel's field of 15 digits, as every amount is (ADR 0024).</summary>
    public const long MaxPrice = 999_999_999_999_999;

    private readonly List<ProductTranslation> _translations = [];
    private readonly List<ProductSize> _sizes = [];

    private Product()
    {
    }

    private Product(int number, Guid? categoryId, DateTimeOffset createdAt)
    {
        Number = number;
        CategoryId = categoryId;
        IsActive = true;
        CreatedAt = createdAt;
    }

    /// <summary>The model number people read and write (101, 102, …); unique.</summary>
    public int Number { get; private set; }

    /// <summary>Optional for now: the store (Phase 11) is the first to need categories.</summary>
    public Guid? CategoryId { get; private set; }

    /// <summary>A model is never deleted, only deactivated: work orders will point at it.</summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// Whether the store shows the model, off for a new one until someone in the workshop turns it
    /// on (task 11.1, ADR 0060): every model is entered for production, some only for one buyer,
    /// and none goes public by being entered. Independent of <see cref="IsActive"/>: the store
    /// shows a model only while both are on.
    /// </summary>
    public bool IsInStore { get; private set; }

    /// <summary>
    /// What the store sells one bag of the model for, in Rial, or null until the workshop has typed
    /// it (task 11.5, ADR 0079): one price for all its bags, whatever their colour (the developer,
    /// 1405/10/03). The retail price; wholesale prices are apart (8.1, 13.1). A sales order copies it when
    /// it is made, so a new price never changes an old order (Phase 12).
    /// </summary>
    public Money? Price { get; private set; }

    /// <summary>
    /// How large a bag of the model is, for the store (task 11.5b, ADR 0081), while the model has no sizes;
    /// once it has, each size has its own (<see cref="ProductSize.Measures"/>) and these are empty.
    /// </summary>
    public BagMeasures Measures { get; private set; } = BagMeasures.None;

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<ProductTranslation> Translations => _translations.AsReadOnly();

    /// <summary>
    /// The model's sizes in their order, typed or dragged; empty when it has none. Two sizes added
    /// at the same moment can share a position, so the id breaks the tie (as for stages, ADR 0022).
    /// </summary>
    public IReadOnlyList<ProductSize> Sizes => _sizes.OrderBy(size => size.Position).ThenBy(size => size.Id).ToList();

    public bool HasSizes => _sizes.Count > 0;

    public string PersianName => PersianTranslation().Name;

    public string? PersianDescription => PersianTranslation().Description;

    /// <summary>
    /// Its name and description on the store's Arabic or English pages, or null while they show the Persian
    /// (ADR 0084).
    /// </summary>
    public ProductTranslation? TextIn(Locale locale) => _translations.SingleOrDefault(t => t.Locale == locale);

    /// <summary>
    /// A new model with its Persian name and, when it has sizes, their names in order. An empty
    /// <paramref name="sizeNames"/> means the model has no sizes.
    /// </summary>
    public static Result<Product> Create(
        int number,
        string? name,
        string? description,
        Guid? categoryId,
        IReadOnlyList<string?> sizeNames,
        DateTimeOffset createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentNullException.ThrowIfNull(sizeNames);

        var persianName = CatalogText.PersianName(name, NameMaxLength);
        if (persianName.IsFailure)
        {
            return persianName.Error;
        }

        var persianDescription = Description(description);
        if (persianDescription?.Length > DescriptionMaxLength)
        {
            return CatalogErrors.DescriptionTooLong;
        }

        if (sizeNames.Count > MaxSizes)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeNames), $"A model has at most {MaxSizes} sizes.");
        }

        var product = new Product(number, categoryId, createdAt);
        product._translations.Add(new ProductTranslation(Locale.Fa, persianName.Value, persianDescription));

        foreach (var sizeName in sizeNames)
        {
            var persianSize = CatalogText.PersianName(sizeName, ProductSize.NameMaxLength);
            if (persianSize.IsFailure)
            {
                return persianSize.Error;
            }

            if (product._sizes.Any(size => size.PersianName == persianSize.Value))
            {
                return CatalogErrors.SizeNameDuplicate;
            }

            product._sizes.Add(new ProductSize(product._sizes.Count + 1, persianSize.Value));
        }

        return product;
    }

    /// <summary>
    /// The name, description and category, as saved from the model's page. The number never
    /// changes: it is written on paper. The caller checks that the name is not another model's
    /// and that a newly chosen category exists and is active, because those are other rows.
    /// </summary>
    public Result Update(string? name, string? description, Guid? categoryId)
    {
        var persianName = CatalogText.PersianName(name, NameMaxLength);
        if (persianName.IsFailure)
        {
            return persianName.Error;
        }

        var persianDescription = Description(description);
        if (persianDescription?.Length > DescriptionMaxLength)
        {
            return CatalogErrors.DescriptionTooLong;
        }

        // Changed in place, so the audit records only the fields that really changed.
        PersianTranslation().Change(persianName.Value, persianDescription);
        CategoryId = categoryId;
        return Result.Success();
    }

    /// <summary>
    /// The model's name and description, and its sizes' names, in one of the store's other languages, typed
    /// together by whoever knows it (task 11.5c, ADR 0084). An empty one is taken off, the store then showing the
    /// Persian. All of them or none: a refused one leaves the rest as they were. A size not named here keeps
    /// what it has, since it was added while the page was open. The caller checks that the name is no other
    /// model's, because that is another row.
    /// </summary>
    public Result Translate(Locale locale, string? name, string? description, IReadOnlyDictionary<Guid, string?> sizeNames)
    {
        ArgumentNullException.ThrowIfNull(sizeNames);

        var newName = StoreLanguage.Name(name, locale, NameMaxLength);
        if (newName.IsFailure)
        {
            return newName.Error;
        }

        var newDescription = StoreLanguage.Description(description, locale, DescriptionMaxLength);
        if (newDescription.IsFailure)
        {
            return newDescription.Error;
        }

        // A page with its text in English under a name in Persian would look half made.
        if (newName.Value is null && newDescription.Value is not null)
        {
            return CatalogErrors.NameRequired;
        }

        var sizes = _sizes.ToDictionary(size => size, size => size.NameIn(locale));
        foreach (var (sizeId, sizeName) in sizeNames)
        {
            var size = _sizes.SingleOrDefault(s => s.Id == sizeId);
            if (size is null)
            {
                return CatalogErrors.SizeNotFound;
            }

            var newSizeName = StoreLanguage.Name(sizeName, locale, ProductSize.NameMaxLength);
            if (newSizeName.IsFailure)
            {
                return newSizeName.Error;
            }

            sizes[size] = newSizeName.Value;
        }

        // Two sizes a buyer could not tell apart, «Large» and «large» included.
        var named = sizes.Values.OfType<string>().ToList();
        if (named.Distinct(StringComparer.OrdinalIgnoreCase).Count() != named.Count)
        {
            return CatalogErrors.SizeNameDuplicate;
        }

        PutText(locale, newName.Value, newDescription.Value);
        foreach (var (size, sizeName) in sizes)
        {
            size.Translate(locale, sizeName);
        }

        return Result.Success();
    }

    private void PutText(Locale locale, string? name, string? description)
    {
        var row = TextIn(locale);
        if (name is null)
        {
            if (row is not null)
            {
                _translations.Remove(row);
            }
        }
        else if (row is null)
        {
            _translations.Add(new ProductTranslation(locale, name, description));
        }
        else
        {
            row.Change(name, description);
        }
    }

    /// <summary>Takes the model out of use: nothing new is made of it, and what it has stays (ADR 0023).</summary>
    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Shows the model in the store, or takes it out (ADR 0060).</summary>
    public void SetInStore(bool isInStore) => IsInStore = isInStore;

    /// <summary>
    /// The store's price of the model, or none, the store then saying to ask the workshop (ADR 0079).
    /// More than zero: a bag at nothing would be a mistake before every visitor.
    /// </summary>
    public Result SetPrice(Money? price)
    {
        if (price is null)
        {
            Price = null;
            return Result.Success();
        }

        // The use case builds the amount from Rial; another currency is a bug, not a user mistake.
        if (price.Currency != Currency.Irr)
        {
            throw new ArgumentException("The store's price is in Rial (ADR 0002).", nameof(price));
        }

        if (!price.IsPositive)
        {
            return CatalogErrors.PriceNotPositive;
        }

        if (price.Amount > MaxPrice)
        {
            return CatalogErrors.PriceTooLarge;
        }

        Price = price;
        return Result.Success();
    }

    /// <summary>
    /// How large a bag of one of the model's sizes is, or of the model itself when it has none
    /// (<paramref name="sizeId"/> null): a model with sizes has no measures of its own, or the store would
    /// have two answers to one question (ADR 0081).
    /// </summary>
    public Result SetMeasures(Guid? sizeId, BagMeasures measures)
    {
        ArgumentNullException.ThrowIfNull(measures);

        if (sizeId is null)
        {
            if (HasSizes)
            {
                return CatalogErrors.MeasuresOfEachSize;
            }

            Measures = measures;
            return Result.Success();
        }

        var size = _sizes.SingleOrDefault(s => s.Id == sizeId);
        if (size is null)
        {
            return CatalogErrors.SizeNotFound;
        }

        size.Measure(measures);
        return Result.Success();
    }

    /// <summary>
    /// One more size, at the end (decided 1405/09/03). To a model that had none, its measures become this
    /// size's: the bags measured so far were of the size the operator adds first (ADR 0081).
    /// </summary>
    public Result<ProductSize> AddSize(string? name)
    {
        // Nothing new is made of a deactivated model (decided 1405/09/03, task 1.6.2).
        if (!IsActive)
        {
            return CatalogErrors.ProductInactive;
        }

        if (_sizes.Count >= MaxSizes)
        {
            return CatalogErrors.TooManySizes;
        }

        var persianSize = CatalogText.PersianName(name, ProductSize.NameMaxLength);
        if (persianSize.IsFailure)
        {
            return persianSize.Error;
        }

        if (_sizes.Any(size => size.PersianName == persianSize.Value))
        {
            return CatalogErrors.SizeNameDuplicate;
        }

        var hadSizes = HasSizes;
        var position = hadSizes ? _sizes.Max(size => size.Position) + 1 : 1;
        var newSize = new ProductSize(position, persianSize.Value);
        _sizes.Add(newSize);

        if (!hadSizes)
        {
            newSize.Measure(Measures);
            Measures = BagMeasures.None;
        }

        return newSize;
    }

    /// <summary>Corrects a size's name; it stays unique within the model.</summary>
    public Result RenameSize(Guid sizeId, string? name)
    {
        var size = _sizes.SingleOrDefault(s => s.Id == sizeId);
        if (size is null)
        {
            return CatalogErrors.SizeNotFound;
        }

        var persianSize = CatalogText.PersianName(name, ProductSize.NameMaxLength);
        if (persianSize.IsFailure)
        {
            return persianSize.Error;
        }

        if (_sizes.Any(s => s.Id != sizeId && s.PersianName == persianSize.Value))
        {
            return CatalogErrors.SizeNameDuplicate;
        }

        size.Rename(persianSize.Value);
        return Result.Success();
    }

    /// <summary>
    /// Puts the sizes in the order the operator dragged them into, sent as the whole list as for
    /// the stages (ADR 0022). A list that does not name every size exactly once was made from an
    /// old copy, and changes nothing.
    /// </summary>
    public Result ReorderSizes(IReadOnlyList<Guid> orderedIds)
    {
        ArgumentNullException.ThrowIfNull(orderedIds);

        var byId = _sizes.ToDictionary(size => size.Id);
        if (orderedIds.Count != byId.Count
            || orderedIds.Distinct().Count() != orderedIds.Count
            || !orderedIds.All(byId.ContainsKey))
        {
            return CatalogErrors.SizeOrderOutdated;
        }

        for (var index = 0; index < orderedIds.Count; index++)
        {
            byId[orderedIds[index]].MoveTo(index + 1);
        }

        return Result.Success();
    }

    private static string? Description(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private ProductTranslation PersianTranslation() => _translations.Single(t => t.Locale == Locale.Fa);
}
