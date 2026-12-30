using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog;

/// <summary>
/// A text of the catalog as the store shows it, with the language it is really written in
/// (ADR 0060): the asked one, or Persian when that one has no row yet. The store puts the
/// language, and so the direction, on the element that shows it, because a Persian name on an
/// English page reads right to left.
/// </summary>
public sealed record StoreText(string Text, Locale Lang);

/// <summary>A fabric in the store, by its id and its name.</summary>
public sealed record StoreOption(Guid Id, StoreText Name);

/// <summary>
/// A group or a print: what a buyer finds bags by, whose list has an address of its own (task 11.6c, ADR 0090).
/// <paramref name="Number"/> is what the address names it by and never changes; <paramref name="Word"/> stands before it
/// to be read, <c>handbags-1</c>, made from its English name and the same in every language; null while it has none.
/// </summary>
public sealed record StoreTag(int Number, string? Word, StoreText Name);

/// <summary>
/// A group in the store, as a <see cref="StoreTag"/>, with the wide photo the workshop put on the first page for it, or
/// null while it has none and the page shows the group's own bags (task 11.4h, ADR 0087).
/// </summary>
public sealed record StoreGroup(int Number, string? Word, StoreText Name, StorePhoto? Photo);

/// <summary>One of a model's sizes, and how large a bag of it is, or null when nobody has measured it (ADR 0081).</summary>
public sealed record StoreSize(Guid Id, StoreText Name, MeasuresDetails? Measures);

/// <summary>
/// A bag's photo as the store shows it (ADR 0067, ADR 0068): its own size, and the widths it can be
/// asked for in, at <c>/photos/{id}/{width}.avif</c> and <c>.jpg</c>, so each page asks for the one it
/// shows. Its words for those who cannot see it are made by the store from the bag's names.
/// </summary>
public sealed record StorePhoto(Guid Id, int Width, int Height, IReadOnlyList<int> Widths);

/// <summary>
/// What the store shows of the catalog, and the one place that decides it (ADR 0060, task 11.4i):
/// <list type="bullet">
/// <item>a model that is active and turned on for the store;</item>
/// <item>of it, the bags the workshop made by putting their photos in (<see cref="ProductPattern"/>), each
/// with the photos not taken off, in the operator's order (ADR 0068); a bag with none left is gone;</item>
/// <item>a model with no bag left is left out, because a bag's page with nothing to show would look
/// broken: a model's bags come from its photos, so one with none is not yet in the store.</item>
/// </list>
/// A pattern is one such bag, as a buyer sees it (11.0b): one card in the list, one circle on the bag's
/// page, in every size the model has.
/// </summary>
internal static class StoreShelf
{
    /// <summary>The language of a store address, or <see cref="CatalogErrors.StoreLocaleUnknown"/>.</summary>
    public static Result<Locale> LocaleFrom(string? code) => code switch
    {
        "fa" => Locale.Fa,
        "ar" => Locale.Ar,
        "en" => Locale.En,
        _ => CatalogErrors.StoreLocaleUnknown,
    };

    /// <summary>
    /// The models the store shows, newest first, each with only the bags it shows, and the lists
    /// they use; or the one model with <paramref name="number"/>, when it is shown.
    /// </summary>
    public static async Task<Shelf> LoadAsync(IAppDbContext db, int? number, CancellationToken cancellationToken)
    {
        var products = db.Products.AsNoTracking().Where(p => p.IsActive && p.IsInStore);

        if (number is { } wanted)
        {
            products = products.Where(p => p.Number == wanted);
        }

        // The models with their names, then their sizes with theirs, then their bags and photos:
        // queries of their own, because one query joining them all returns every combination of the
        // lists, and the Application cannot ask EF to split it (ADR 0060). The models' own Sizes are
        // therefore not loaded and never read here.
        var models = await products.OrderByDescending(p => p.Number).ToListAsync(cancellationToken);

        var sizes = (await products
                .SelectMany(p => p.Sizes, (p, s) => new { ProductId = p.Id, Size = s })
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.ProductId, row => row.Size);

        // An inactive group is not offered, so a bag in one shows with no group rather than point
        // at a group the store does not list.
        var categoryIds = models.Where(p => p.CategoryId is not null).Select(p => p.CategoryId!.Value).Distinct().ToList();
        var categories = await db.Categories.AsNoTracking()
            .Where(c => c.IsActive && categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var modelIds = models.Select(model => model.Id).ToList();
        var photos = (await db.ProductPhotos.AsNoTracking()
                .Where(photo => modelIds.Contains(photo.ProductId) && photo.RemovedAt == null)
                .ToListAsync(cancellationToken))
            .ToLookup(photo => photo.PatternId);

        var patterns = (await db.ProductPatterns.AsNoTracking()
                .Where(pattern => modelIds.Contains(pattern.ProductId))
                .ToListAsync(cancellationToken))
            .Where(pattern => photos[pattern.Id].Any())
            .ToLookup(pattern => pattern.ProductId);

        // A fabric switched off since is still named: the bag in the photo is still made of it.
        var fabricIds = patterns.SelectMany(model => model).Select(p => p.FabricId).OfType<Guid>().Distinct().ToList();
        var fabrics = await db.Fabrics.AsNoTracking()
            .Where(f => fabricIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        // A print switched off is not offered, as a group is not: it is nothing but a way to find a bag
        // (ADR 0085), so off it says nothing, and back on its bags are found by it again.
        var printIds = patterns.SelectMany(model => model).SelectMany(p => p.PrintIds).Distinct().ToList();
        var prints = await db.Prints.AsNoTracking()
            .Where(p => p.IsActive && printIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var shown = models
            .Select(model => new ShelfModel(
                model,
                model.CategoryId is { } categoryId ? categories.GetValueOrDefault(categoryId) : null,
                sizes[model.Id].OrderBy(size => size.Position).ThenBy(size => size.Id).ToList(),
                Patterns(patterns[model.Id], fabrics, prints, photos)))
            .Where(model => model.Patterns.Count > 0)
            .ToList();

        return new Shelf(shown);
    }

    /// <summary>
    /// A name in <paramref name="locale"/>, or in Persian when it has no row in that language.
    /// Every catalog item has its Persian row (ADR 0006).
    /// </summary>
    public static StoreText Name(IEnumerable<NameTranslation> names, Locale locale)
    {
        var row = names.FirstOrDefault(n => n.Locale == locale) ?? names.Single(n => n.Locale == Locale.Fa);
        return new StoreText(row.Name, row.Locale);
    }

    public static StoreOption Option(Fabric fabric, Locale locale) => new(fabric.Id, Name(fabric.Names, locale));

    public static StoreTag Tag(Category group, Locale locale) => new(group.Number, group.AddressWord, Name(group.Names, locale));

    public static StoreTag Tag(Print print, Locale locale) => new(print.Number, print.AddressWord, Name(print.Names, locale));

    public static StoreSize Size(ProductSize size, Locale locale) => new(size.Id, Name(size.Names, locale), Measures(size.Measures));

    /// <summary>A bag's measures in every language, being numbers, or null when none was typed, for the page to say nothing.</summary>
    public static MeasuresDetails? Measures(BagMeasures measures) => measures == BagMeasures.None ? null : MeasuresDetails.Of(measures);

    public static StorePhoto Photo(ProductPhoto photo) =>
        new(photo.Id, photo.Width, photo.Height, ProductPhoto.WidthsOf(photo.Width));

    public static StorePhoto Photo(StorePagePhoto photo) =>
        new(photo.Id, photo.Width, photo.Height, ProductPhoto.WidthsOf(photo.Width));

    /// <summary>The model's name in <paramref name="locale"/>, or in Persian.</summary>
    public static StoreText ModelName(Product model, Locale locale)
    {
        var row = model.Translations.FirstOrDefault(t => t.Locale == locale) ?? Persian(model);
        return new StoreText(row.Name, row.Locale);
    }

    /// <summary>
    /// The model's description in <paramref name="locale"/>, or in Persian, or none. Taken apart
    /// from the name, so a model whose Arabic row has a name and no description shows the Persian
    /// description rather than none.
    /// </summary>
    public static StoreText? ModelDescription(Product model, Locale locale)
    {
        var row = model.Translations.FirstOrDefault(t => t.Locale == locale && t.Description is not null);
        if (row is not null)
        {
            return new StoreText(row.Description!, row.Locale);
        }

        var persian = Persian(model);
        return persian.Description is null ? null : new StoreText(persian.Description, Locale.Fa);
    }

    /// <summary>
    /// The model's price in Rial, on the Persian pages alone (ADR 0060 point 15): an Arabic or English
    /// answer never carries it, rather than the store hiding one it was sent. Null too until the workshop
    /// has typed one (ADR 0079).
    /// </summary>
    public static long? Price(Product model, Locale locale) => locale == Locale.Fa ? model.Price?.Amount : null;

    private static ProductTranslation Persian(Product model) => model.Translations.Single(t => t.Locale == Locale.Fa);

    /// <summary>
    /// The model's bags that still have a photo, in the order they were made. A pattern's key is the
    /// bag's number in its model, never given again, so an address or a code a buyer was told never
    /// comes to name another bag. Its colours are the operator's where he put the guess right (ADR 0071),
    /// else its first photo's guess (ADR 0069).
    /// </summary>
    private static List<ShelfPattern> Patterns(
        IEnumerable<ProductPattern> patterns,
        Dictionary<Guid, Fabric> fabrics,
        Dictionary<Guid, Print> prints,
        ILookup<Guid, ProductPhoto> photos) =>
        patterns
            .OrderBy(pattern => pattern.Number)
            .Select(pattern =>
            {
                var inOrder = ProductPhoto.InOrder(photos[pattern.Id]).ToList();
                return new ShelfPattern(
                    pattern.Id,
                    pattern.Number,
                    pattern.FabricId is { } fabricId ? fabrics.GetValueOrDefault(fabricId) : null,
                    pattern.PrintIds.Where(prints.ContainsKey).Select(id => prints[id]).OrderBy(print => print.Number).ToList(),
                    pattern.ColoursShown(inOrder[0].Colours),
                    pattern.IsSoldOut,
                    inOrder);
            })
            .ToList();
}

/// <summary>The models the store shows, each with only what it shows of them.</summary>
internal sealed record Shelf(IReadOnlyList<ShelfModel> Models);

/// <summary>
/// A shown model, its group when that is active, all its sizes in their order, and its bags in the
/// store. <see cref="Product.Sizes"/> of <paramref name="Model"/> is not loaded: its sizes are these.
/// </summary>
internal sealed record ShelfModel(Product Model, Category? Group, IReadOnlyList<ProductSize> Sizes, IReadOnlyList<ShelfPattern> Patterns);

/// <summary>
/// One of a model's bags in the store, sold in every size of its model: what it is made of or nothing,
/// the active prints it is found by, its colours, whether it is sold out, and its photos in the operator's order,
/// the first being the main one, never none.
/// </summary>
internal sealed record ShelfPattern(
    Guid Id,
    int Key,
    Fabric? Fabric,
    IReadOnlyList<Print> Prints,
    IReadOnlyList<ColourFamily> Colours,
    bool IsSoldOut,
    IReadOnlyList<ProductPhoto> Photos);
