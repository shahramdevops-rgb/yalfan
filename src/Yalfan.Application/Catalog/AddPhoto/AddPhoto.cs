using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.AddPhoto;

/// <summary>
/// One more photo of one of a model's bags in the store, after the others; or, with no
/// <paramref name="PatternId"/>, a new bag made by this photo, its first (task 11.4i, ADR 0067). Every staff
/// role may, as for the rest of the catalog, because the workshop puts the photos in itself. A switched-off
/// model takes photos too: a new one may be photographed before it is turned on.
/// </summary>
public sealed record AddPhotoCommand(Guid ProductId, Guid? PatternId, ReadOnlyMemory<byte> Picture);

internal sealed class AddPhotoHandler(IAppDbContext db, IPhotoFiles files, IClock clock)
    : ICommandHandler<AddPhotoCommand, IReadOnlyList<PatternDetails>>
{
    public async Task<Result<IReadOnlyList<PatternDetails>>> Handle(AddPhotoCommand command, CancellationToken cancellationToken)
    {
        var (productId, patternId, picture) = command;

        if (!await db.Products.AnyAsync(product => product.Id == productId, cancellationToken))
        {
            return CatalogErrors.ProductNotFound;
        }

        // Before the picture is worked on, which takes seconds.
        if (patternId is { } id)
        {
            var pattern = await ModelPatterns.FindAsync(db, productId, id, cancellationToken);
            if (pattern is null)
            {
                return CatalogErrors.PatternNotFound;
            }

            var room = ProductPhoto.CheckRoom(await ModelPatterns.LoadPhotosAsync(db, pattern.Id, cancellationToken));
            if (room.IsFailure)
            {
                return room.Error;
            }
        }

        var photoId = Guid.CreateVersion7();
        var saved = await files.SaveAsync(photoId, picture, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        ProductPattern? made = null;
        try
        {
            var added = await AddAsync(photoId, productId, patternId, saved.Value, cancellationToken);
            if (added.IsFailure)
            {
                files.Remove(photoId);
                return added.Error;
            }

            made = patternId is null ? added.Value : null;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (made is not null)
        {
            files.Remove(photoId);
            // The failed save was rolled back. A bag made in the same moment took the number, which the
            // unique index keeps for one bag: a stable answer, as the ledger gives one (ADR 0038 point 9).
            var number = made.Number;
            if (await db.ProductPatterns.AnyAsync(each => each.ProductId == productId && each.Number == number, cancellationToken))
            {
                return CatalogErrors.PatternMadeMeanwhile;
            }

            throw;
        }
        catch
        {
            // No row points at the files, so nothing would ever delete them.
            files.Remove(photoId);
            throw;
        }

        return Result.Success(await ModelPatterns.InOrderAsync(db, productId, cancellationToken));
    }

    /// <summary>The photo's row, and its bag's when it makes one, read again after the seconds the files took.</summary>
    private async Task<Result<ProductPattern>> AddAsync(
        Guid photoId, Guid productId, Guid? patternId, SavedPhoto saved, CancellationToken cancellationToken)
    {
        ProductPattern? pattern;
        List<ProductPhoto> others;
        if (patternId is { } id)
        {
            // Another photo may have been added, dragged or taken off meanwhile; the last taking the bag with it.
            pattern = await ModelPatterns.FindAsync(db, productId, id, cancellationToken);
            if (pattern is null)
            {
                return CatalogErrors.PatternNotFound;
            }

            others = await ModelPatterns.LoadPhotosAsync(db, pattern.Id, cancellationToken);
        }
        else
        {
            var all = await db.ProductPatterns.Where(each => each.ProductId == productId).ToListAsync(cancellationToken);
            pattern = ProductPattern.Create(Guid.CreateVersion7(), all, productId, clock.UtcNow);
            db.ProductPatterns.Add(pattern);
            others = [];
        }

        var added = ProductPhoto.Add(photoId, pattern, others, saved.Width, saved.Height, saved.Colours, clock.UtcNow);
        if (added.IsFailure)
        {
            return added.Error;
        }

        db.ProductPhotos.Add(added.Value);
        return Result.Success(pattern);
    }
}
