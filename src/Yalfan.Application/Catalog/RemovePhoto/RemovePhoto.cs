using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.RemovePhoto;

/// <summary>
/// Takes a photo off its bag and deletes its files; the row stays for the history (ADR 0067). The bag's last
/// takes the bag with it, from the panel and the store (task 11.4i).
/// </summary>
public sealed record RemovePhotoCommand(Guid ProductId, Guid PhotoId);

internal sealed class RemovePhotoHandler(IAppDbContext db, IPhotoFiles files, IClock clock)
    : ICommandHandler<RemovePhotoCommand, IReadOnlyList<PatternDetails>>
{
    public async Task<Result<IReadOnlyList<PatternDetails>>> Handle(RemovePhotoCommand command, CancellationToken cancellationToken)
    {
        var photo = await db.ProductPhotos.SingleOrDefaultAsync(
            p => p.Id == command.PhotoId && p.ProductId == command.ProductId && p.RemovedAt == null,
            cancellationToken);
        if (photo is null)
        {
            return CatalogErrors.PhotoNotFound;
        }

        // The files first: should one of the two steps fail, the photo is still in the panel to be
        // removed again, never said to be gone while its address still opens it.
        files.Remove(photo.Id);

        photo.Remove(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelPatterns.InOrderAsync(db, command.ProductId, cancellationToken));
    }
}
