using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;

namespace Yalfan.Application.Catalog;

/// <summary>
/// A model's photo as the panel shows it (ADR 0067): which fabric and colour it is of, its own size,
/// and the widths it can be asked for in, at <c>/photos/{id}/{width}.avif</c> and <c>.jpg</c>.
/// </summary>
public sealed record PhotoDetails(Guid Id, Guid FabricId, Guid ColourId, int Width, int Height, IReadOnlyList<int> Widths);

/// <summary>
/// Reads a model's photos. Every change answers all of them, in order, so the page shows exactly
/// what was saved. Those taken off are never read here.
/// </summary>
internal static class ModelPhotos
{
    /// <summary>The photos of one fabric and colour, tracked, to be changed and saved.</summary>
    public static Task<List<ProductPhoto>> LoadPatternAsync(
        IAppDbContext db,
        Guid productId,
        Guid fabricId,
        Guid colourId,
        CancellationToken cancellationToken) =>
        db.ProductPhotos
            .Where(photo => photo.ProductId == productId && photo.FabricId == fabricId && photo.ColourId == colourId && photo.RemovedAt == null)
            .ToListAsync(cancellationToken);

    public static async Task<IReadOnlyList<PhotoDetails>> InOrderAsync(IAppDbContext db, Guid productId, CancellationToken cancellationToken)
    {
        var photos = await db.ProductPhotos.AsNoTracking()
            .Where(photo => photo.ProductId == productId && photo.RemovedAt == null)
            .ToListAsync(cancellationToken);

        return ProductPhoto.InOrder(photos)
            .Select(photo => new PhotoDetails(
                photo.Id, photo.FabricId, photo.ColourId, photo.Width, photo.Height, ProductPhoto.WidthsOf(photo.Width)))
            .ToList();
    }
}
