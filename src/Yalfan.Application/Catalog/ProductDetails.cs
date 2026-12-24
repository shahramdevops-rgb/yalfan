using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;

namespace Yalfan.Application.Catalog;

/// <summary>
/// A model as the panel shows it, with every name in Persian. The category carries its active flag, so
/// the model's page can mark one that has been deactivated since (ADR 0022); sizes have no flag. <paramref name="IsInStore"/> is the store's switch (ADR 0060), and
/// <paramref name="Price"/> what the store sells it for, in Rial, or null (ADR 0079).
/// <paramref name="Measures"/> are the model's own while it has no sizes (ADR 0081).
/// </summary>
public sealed record ProductDetails(
    Guid Id,
    int Number,
    string Name,
    string? Description,
    CatalogListItem? Category,
    bool IsActive,
    bool IsInStore,
    long? Price,
    MeasuresDetails Measures,
    IReadOnlyList<SizeDetails> Sizes);

/// <summary>One of the model's sizes, and how large a bag of it is (ADR 0081).</summary>
public sealed record SizeDetails(Guid Id, string Name, MeasuresDetails Measures);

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
            category is null ? null : new CatalogListItem(category.Id, category.PersianName, category.IsActive),
            product.IsActive,
            product.IsInStore,
            product.Price?.Amount,
            MeasuresDetails.Of(product.Measures),
            product.Sizes.Select(s => new SizeDetails(s.Id, s.PersianName, MeasuresDetails.Of(s.Measures))).ToList());
    }
}
