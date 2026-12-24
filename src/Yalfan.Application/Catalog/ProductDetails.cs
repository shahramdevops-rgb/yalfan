using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog;

/// <summary>
/// A model as the panel shows it, its names in Persian. <paramref name="Translations"/> are its texts in the
/// store's other languages, typed in the store's part of its page alone (ADR 0084). The category carries its active flag, so
/// the model's page can mark one that has been deactivated since (ADR 0022); sizes have no flag. <paramref name="IsInStore"/> is the store's switch (ADR 0060), and
/// <paramref name="Price"/> what the store sells it for, in Rial, or null (ADR 0079).
/// <paramref name="Measures"/> are the model's own while it has no sizes (ADR 0081).
/// </summary>
public sealed record ProductDetails(
    Guid Id,
    int Number,
    string Name,
    string? Description,
    ProductTranslations Translations,
    CatalogListItem? Category,
    bool IsActive,
    bool IsInStore,
    long? Price,
    MeasuresDetails Measures,
    IReadOnlyList<SizeDetails> Sizes);

/// <summary>One of the model's sizes, its name in the store's other languages, and how large a bag of it is (ADR 0081).</summary>
public sealed record SizeDetails(Guid Id, string Name, NameTranslations Translations, MeasuresDetails Measures);

/// <summary>A model's texts in the store's other languages, each null while the store shows the Persian.</summary>
public sealed record ProductTranslations(ProductText? Ar, ProductText? En);

/// <summary>A model's name and description in one language, the description null while the store shows the Persian.</summary>
public sealed record ProductText(string Name, string? Description);

/// <summary>
/// Loads a model to change it, and answers it as the panel shows it. Every change on the model's
/// page answers the whole model, so the page shows exactly what was saved.
/// </summary>
internal static class ProductRecords
{
    /// <summary>The model with its sizes, tracked, to be changed and saved.</summary>
    public static Task<Product?> LoadAsync(IAppDbContext db, Guid id, CancellationToken cancellationToken) =>
        db.Products
            .Include(p => p.Sizes)
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public static async Task<ProductDetails> DetailsAsync(IAppDbContext db, Product product, CancellationToken cancellationToken)
    {
        var category = product.CategoryId is { } categoryId
            ? await db.Categories.AsNoTracking().SingleAsync(c => c.Id == categoryId, cancellationToken)
            : null;

        return new ProductDetails(
            product.Id,
            product.Number,
            product.PersianName,
            product.PersianDescription,
            new ProductTranslations(TextIn(product, Locale.Ar), TextIn(product, Locale.En)),
            category is null ? null : CatalogListItem.Of(category),
            product.IsActive,
            product.IsInStore,
            product.Price?.Amount,
            MeasuresDetails.Of(product.Measures),
            product.Sizes.Select(s => new SizeDetails(
                s.Id, s.PersianName, new NameTranslations(s.NameIn(Locale.Ar), s.NameIn(Locale.En)), MeasuresDetails.Of(s.Measures))).ToList());
    }

    private static ProductText? TextIn(Product product, Locale locale) =>
        product.TextIn(locale) is { } text ? new ProductText(text.Name, text.Description) : null;
}
