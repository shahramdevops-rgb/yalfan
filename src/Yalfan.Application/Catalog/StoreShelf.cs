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

/// <summary>A group, fabric, colour or size in the store, by its id and its name.</summary>
public sealed record StoreOption(Guid Id, StoreText Name);

/// <summary>
/// A bag's photo as the store shows it (ADR 0067, ADR 0068): its own size, and the widths it can be
/// asked for in, at <c>/photos/{id}/{width}.avif</c> and <c>.jpg</c>, so each page asks for the one it
/// shows. Its words for those who cannot see it are made by the store from the bag's names.
/// </summary>
public sealed record StorePhoto(Guid Id, int Width, int Height, IReadOnlyList<int> Widths);

/// <summary>
/// What the store shows of the catalog, and the one place that decides it (ADR 0060):
/// <list type="bullet">
/// <item>a model that is active and turned on for the store;</item>
/// <item>of it, the bags (variants) that are active and whose fabric and colour are active, because
/// an inactive one is no longer made (ADR 0022);</item>
/// <item>a model none of whose bags is shown is left out, because a bag's page without a pattern
/// to choose would look broken;</item>
/// <item>of a shown pattern, the photos not taken off, in the operator's order (ADR 0068); a pattern
/// not shown sends none, so a photo of a cloth no longer made stays unknown to the public.</item>
/// </list>
/// A pattern is a fabric and colour of a model, as a buyer sees it (11.0b): one card in the list,
/// one circle on the bag's page, in every size the model has.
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

        // The models with their names, then their bags, then their sizes with theirs: three
        // queries, because one query joining them all returns every combination of the three
        // lists, and the Application cannot ask EF to split it (ADR 0060). The models' own
        // Sizes and Variants are therefore not loaded and never read here.
        var models = await products.OrderByDescending(p => p.Number).ToListAsync(cancellationToken);

        var bags = (await products
                .SelectMany(p => p.Variants, (p, v) => new { ProductId = p.Id, Bag = v })
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.ProductId, row => row.Bag);

        var sizes = (await products
                .SelectMany(p => p.Sizes, (p, s) => new { ProductId = p.Id, Size = s })
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.ProductId, row => row.Size);

        var fabricIds = bags.SelectMany(model => model).Select(v => v.FabricId).Distinct().ToList();
        var fabrics = await db.Fabrics.AsNoTracking()
            .Where(f => f.IsActive && fabricIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        var colourIds = bags.SelectMany(model => model).Select(v => v.ColourId).Distinct().ToList();
        var colours = await db.Colours.AsNoTracking()
            .Where(c => c.IsActive && colourIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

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
            .ToLookup(photo => (photo.ProductId, photo.FabricId, photo.ColourId));

        var shown = models
            .Select(model => new ShelfModel(
                model,
                model.CategoryId is { } categoryId ? categories.GetValueOrDefault(categoryId) : null,
                sizes[model.Id].OrderBy(size => size.Position).ThenBy(size => size.Id).ToList(),
                Patterns(model.Id, bags[model.Id], fabrics, colours, photos)))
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

    public static StoreOption Option(Guid id, IEnumerable<NameTranslation> names, Locale locale) => new(id, Name(names, locale));

    public static StorePhoto Photo(ProductPhoto photo) =>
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

    private static ProductTranslation Persian(Product model) => model.Translations.Single(t => t.Locale == Locale.Fa);

    /// <summary>
    /// The model's patterns that have a bag to show, in the order they were added. A pattern's key
    /// is the lowest number among all its bags, shown or not, so it never changes: bags are never
    /// deleted, and a bag switched off or a size added later does not move it.
    /// </summary>
    private static List<ShelfPattern> Patterns(
        Guid modelId,
        IEnumerable<Variant> bags,
        Dictionary<Guid, Fabric> fabrics,
        Dictionary<Guid, Colour> colours,
        ILookup<(Guid ProductId, Guid FabricId, Guid ColourId), ProductPhoto> photos) =>
        bags
            .GroupBy(v => (v.FabricId, v.ColourId))
            .Select(pattern => new
            {
                Key = pattern.Min(v => v.Number),
                Fabric = fabrics.GetValueOrDefault(pattern.Key.FabricId),
                Colour = colours.GetValueOrDefault(pattern.Key.ColourId),
                Bags = pattern.Where(v => v.IsActive).OrderBy(v => v.Number).ToList(),
            })
            .Where(pattern => pattern.Fabric is not null && pattern.Colour is not null && pattern.Bags.Count > 0)
            .OrderBy(pattern => pattern.Key)
            .Select(pattern => new ShelfPattern(
                pattern.Key,
                pattern.Fabric!,
                pattern.Colour!,
                pattern.Bags,
                ProductPhoto.InOrder(photos[(modelId, pattern.Fabric!.Id, pattern.Colour!.Id)]).ToList()))
            .ToList();
}

/// <summary>The models the store shows, each with only what it shows of them.</summary>
internal sealed record Shelf(IReadOnlyList<ShelfModel> Models);

/// <summary>
/// A shown model, its group when that is active, all its sizes in their order, and its shown
/// patterns. <see cref="Product.Sizes"/> and <see cref="Product.Variants"/> of
/// <paramref name="Model"/> are not loaded: its sizes and bags are these.
/// </summary>
internal sealed record ShelfModel(Product Model, Category? Group, IReadOnlyList<ProductSize> Sizes, IReadOnlyList<ShelfPattern> Patterns);

/// <summary>
/// One fabric and colour of a model, with its shown bags (one per size, or one) and its photos in the
/// operator's order, the first being the main one.
/// </summary>
internal sealed record ShelfPattern(int Key, Fabric Fabric, Colour Colour, IReadOnlyList<Variant> Bags, IReadOnlyList<ProductPhoto> Photos);
