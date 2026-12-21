using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.AddPhoto;

/// <summary>
/// One more photo of a model in a fabric and colour it is still made in, after the others (ADR 0067). Every
/// staff role may, as for the rest of the catalog, because the workshop puts the photos in itself.
/// </summary>
public sealed record AddPhotoCommand(Guid ProductId, Guid FabricId, Guid ColourId, ReadOnlyMemory<byte> Picture);

internal sealed class AddPhotoHandler(IAppDbContext db, IPhotoFiles files, IClock clock)
    : ICommandHandler<AddPhotoCommand, IReadOnlyList<PhotoDetails>>
{
    public async Task<Result<IReadOnlyList<PhotoDetails>>> Handle(AddPhotoCommand command, CancellationToken cancellationToken)
    {
        var (productId, fabricId, colourId, picture) = command;

        var bags = await db.Products
            .Where(product => product.Id == productId)
            .Select(product => new
            {
                // As the store counts one still made (ADR 0060): a bag in it, its fabric and its colour are on.
                IsMade = product.Variants.Any(bag => bag.FabricId == fabricId && bag.ColourId == colourId && bag.IsActive)
                    && db.Fabrics.Any(fabric => fabric.Id == fabricId && fabric.IsActive)
                    && db.Colours.Any(colour => colour.Id == colourId && colour.IsActive),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (bags is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        if (!bags.IsMade)
        {
            return CatalogErrors.PatternNotFound;
        }

        // Before the picture is worked on, which takes seconds.
        var room = ProductPhoto.CheckRoom(await ModelPhotos.LoadPatternAsync(db, productId, fabricId, colourId, cancellationToken));
        if (room.IsFailure)
        {
            return room.Error;
        }

        var id = Guid.CreateVersion7();
        var saved = await files.SaveAsync(id, picture, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        try
        {
            // Read again: another photo may have been added, or dragged, meanwhile.
            var others = await ModelPhotos.LoadPatternAsync(db, productId, fabricId, colourId, cancellationToken);
            var added = ProductPhoto.Add(
                id, others, productId, fabricId, colourId, saved.Value.Width, saved.Value.Height, clock.UtcNow);
            if (added.IsFailure)
            {
                files.Remove(id);
                return added.Error;
            }

            db.ProductPhotos.Add(added.Value);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // No row points at the files, so nothing would ever delete them.
            files.Remove(id);
            throw;
        }

        return Result.Success(await ModelPhotos.InOrderAsync(db, productId, cancellationToken));
    }
}
