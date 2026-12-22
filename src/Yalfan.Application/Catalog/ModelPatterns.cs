using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;

namespace Yalfan.Application.Catalog;

/// <summary>
/// A photo as the panel shows it (ADR 0067): its own size, and the widths it can be asked for in, at
/// <c>/photos/{id}/{width}.avif</c> and <c>.jpg</c>.
/// </summary>
public sealed record PhotoDetails(Guid Id, int Width, int Height, IReadOnlyList<int> Widths);

/// <summary>
/// One of a model's bags in the store as the panel shows it (task 11.4i): its number, the second half of
/// the code a buyer says on the telephone, what it is made of or nothing, and its photos in the operator's
/// order, the first being the main one.
/// </summary>
public sealed record PatternDetails(Guid Id, int Number, Guid? FabricId, IReadOnlyList<PhotoDetails> Photos);

/// <summary>
/// Reads a model's bags in the store and their photos. Every change answers all of them, in order, so the
/// page shows exactly what was saved. A bag whose photos have all been taken off is gone, and a photo taken
/// off is never read here.
/// </summary>
internal static class ModelPatterns
{
    /// <summary>One of the model's bags that still has a photo, tracked, to be changed and saved; or null.</summary>
    public static Task<ProductPattern?> FindAsync(IAppDbContext db, Guid productId, Guid patternId, CancellationToken cancellationToken) =>
        db.ProductPatterns
            .Where(pattern => pattern.Id == patternId && pattern.ProductId == productId)
            .Where(pattern => db.ProductPhotos.Any(photo => photo.PatternId == pattern.Id && photo.RemovedAt == null))
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>The photos of one bag, tracked, to be changed and saved.</summary>
    public static Task<List<ProductPhoto>> LoadPhotosAsync(IAppDbContext db, Guid patternId, CancellationToken cancellationToken) =>
        db.ProductPhotos
            .Where(photo => photo.PatternId == patternId && photo.RemovedAt == null)
            .ToListAsync(cancellationToken);

    /// <summary>The model's bags that still have a photo, in the order they were made.</summary>
    public static async Task<IReadOnlyList<PatternDetails>> InOrderAsync(IAppDbContext db, Guid productId, CancellationToken cancellationToken)
    {
        var photos = (await db.ProductPhotos.AsNoTracking()
                .Where(photo => photo.ProductId == productId && photo.RemovedAt == null)
                .ToListAsync(cancellationToken))
            .ToLookup(photo => photo.PatternId);

        var patterns = await db.ProductPatterns.AsNoTracking()
            .Where(pattern => pattern.ProductId == productId)
            .OrderBy(pattern => pattern.Number)
            .ToListAsync(cancellationToken);

        return patterns
            .Where(pattern => photos[pattern.Id].Any())
            .Select(pattern => new PatternDetails(
                pattern.Id,
                pattern.Number,
                pattern.FabricId,
                ProductPhoto.InOrder(photos[pattern.Id])
                    .Select(photo => new PhotoDetails(photo.Id, photo.Width, photo.Height, ProductPhoto.WidthsOf(photo.Width)))
                    .ToList()))
            .ToList();
    }
}
