using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.RemoveStorePagePhoto;

/// <summary>
/// Takes the workshop's own photo off a place of the store's first page and deletes its files; the page then
/// shows the bags' own there again (task 11.4h, ADR 0087).
/// </summary>
public sealed record RemoveStorePagePhotoCommand(Guid PhotoId);

internal sealed class RemoveStorePagePhotoHandler(IAppDbContext db, IPhotoFiles files, IClock clock)
    : ICommandHandler<RemoveStorePagePhotoCommand, StorePageDetails>
{
    public async Task<Result<StorePageDetails>> Handle(RemoveStorePagePhotoCommand command, CancellationToken cancellationToken)
    {
        var photo = await db.StorePagePhotos.SingleOrDefaultAsync(
            each => each.Id == command.PhotoId && each.RemovedAt == null, cancellationToken);
        if (photo is null)
        {
            return CatalogErrors.PhotoNotFound;
        }

        // The files first, as for a bag's photo (RemovePhoto): never said to be gone while its address opens it.
        files.Remove(photo.Id);

        photo.Remove(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return await StorePagePlaces.ReadAsync(db, cancellationToken);
    }
}
