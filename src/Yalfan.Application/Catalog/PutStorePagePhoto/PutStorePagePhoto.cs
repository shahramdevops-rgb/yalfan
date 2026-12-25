using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.PutStorePagePhoto;

/// <summary>
/// A photo of the workshop's own put in a place of the store's first page, instead of the one there (task
/// 11.4h, ADR 0087). <paramref name="CategoryId"/> says which group, for a group's place alone;
/// <paramref name="Replaces"/> which photo the page showed there, none for an empty place, so one put in since
/// by someone else is not deleted unseen. Every staff role may, as for the bags' photos.
/// </summary>
public sealed record PutStorePagePhotoCommand(
    StorePagePlace Place, Guid? CategoryId, Guid? Replaces, ReadOnlyMemory<byte> Picture);

public sealed class PutStorePagePhotoValidator : AbstractValidator<PutStorePagePhotoCommand>
{
    public PutStorePagePhotoValidator()
    {
        RuleFor(command => command.Place).IsInEnum();
        RuleFor(command => command.CategoryId).NotNull().When(command => command.Place == StorePagePlace.Group);
    }
}

internal sealed partial class PutStorePagePhotoHandler(
    IAppDbContext db, IPhotoFiles files, IClock clock, ILogger<PutStorePagePhotoHandler> logger)
    : ICommandHandler<PutStorePagePhotoCommand, StorePageDetails>
{
    public async Task<Result<StorePageDetails>> Handle(PutStorePagePhotoCommand command, CancellationToken cancellationToken)
    {
        var place = command.Place;
        var categoryId = place == StorePagePlace.Group ? command.CategoryId : null;

        // Before the picture is worked on, which takes seconds.
        if (categoryId is { } id && !await db.Categories.AnyAsync(category => category.Id == id, cancellationToken))
        {
            return CatalogErrors.CategoryNotFound;
        }

        if (await AnotherThereAsync())
        {
            return CatalogErrors.PagePhotoPutMeanwhile;
        }

        var photoId = Guid.CreateVersion7();
        var saved = await files.SaveAsync(photoId, command.Picture, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        StorePagePhoto? before;
        try
        {
            before = await db.StorePagePhotos.SingleOrDefaultAsync(
                photo => photo.Place == place && photo.CategoryId == categoryId && photo.RemovedAt == null,
                cancellationToken);

            // Put in while the picture was worked on.
            if (before is not null && before.Id != command.Replaces)
            {
                files.Remove(photoId);
                return CatalogErrors.PagePhotoPutMeanwhile;
            }

            before?.Remove(clock.UtcNow);
            db.StorePagePhotos.Add(StorePagePhoto.Put(photoId, place, categoryId, saved.Value.Width, saved.Value.Height, clock.UtcNow));
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            files.Remove(photoId);

            // The failed save was rolled back. Another photo put here in the same moment stands in the place,
            // which the unique index keeps for one: a stable answer, as for two bags made at once (AddPhoto).
            if (await AnotherThereAsync())
            {
                return CatalogErrors.PagePhotoPutMeanwhile;
            }

            throw;
        }
        catch
        {
            // No row points at the files, so nothing would ever delete them.
            files.Remove(photoId);
            throw;
        }

        // The other way round from a photo taken off, whose files go first (RemovePhoto): a save that failed
        // here would leave the first page with a gap. Files that cannot be deleted now are removed within a
        // day or two by the API itself, their row being taken off (ADR 0083 point 4).
        if (before is not null)
        {
            try
            {
                files.Remove(before.Id);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                LogFilesLeft(logger, before.Id, exception);
            }
        }

        return await StorePagePlaces.ReadAsync(db, cancellationToken);

        Task<bool> AnotherThereAsync() => StorePagePlaces.InUse(db).AnyAsync(
            photo => photo.Place == place && photo.CategoryId == categoryId && photo.Id != command.Replaces, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "The files of the photo {Photo}, replaced on the store's first page, could not be deleted now; the daily look at the photos' folders removes them (ADR 0083)")]
    private static partial void LogFilesLeft(ILogger logger, Guid photo, Exception exception);
}
