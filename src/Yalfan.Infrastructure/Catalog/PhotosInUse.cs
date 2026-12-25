using Yalfan.Application.Common;

namespace Yalfan.Infrastructure.Catalog;

/// <summary>
/// Every photo the database uses, by its id: the bags' (ADR 0067) and those of the store's first page (task
/// 11.4h, ADR 0087), none taken off. The one place that says so for the photos' folders, which all lie side by
/// side: the sweep deletes the ones not here (ADR 0083), and the restore gives back only these (ADR 0075). The
/// nightly backup reads the same two tables from its dump (deploy/db/backup.sh), so a third is added there too.
/// </summary>
internal static class PhotosInUse
{
    public static IQueryable<Guid> Of(IAppDbContext db) =>
        db.ProductPhotos.Where(photo => photo.RemovedAt == null).Select(photo => photo.Id)
            .Concat(db.StorePagePhotos.Where(photo => photo.RemovedAt == null).Select(photo => photo.Id));
}
