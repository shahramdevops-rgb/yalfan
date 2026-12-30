using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog;

/// <summary>
/// The places of the store's first page that take a photo of the workshop's own, as the panel shows them
/// (task 11.4h, ADR 0087), each with its photo or null: the top; each group; and the workshop's three steps. And the
/// workshop's texts on every bag's page, which the panel writes on the same page (task 11.5e, ADR 0095), with what the
/// post costs, which stands under the delivery's (task 12.2, ADR 0100).
/// </summary>
public sealed record StorePageDetails(
    PhotoDetails? Top,
    IReadOnlyList<StorePageGroup> Groups,
    PhotoDetails? Cutting,
    PhotoDetails? Sewing,
    PhotoDetails? Checking,
    StoreNotesDetails Notes,
    PostChargeDetails Post);

/// <summary>
/// What the post costs a buyer, in Rial, and from what purchase on it is free, or null for never. A change names the
/// <paramref name="Revision"/> it was made on.
/// </summary>
public sealed record PostChargeDetails(long Price, long? FreeFrom, int Revision);

/// <summary>The three texts of every bag's page, each in its languages (ADR 0095).</summary>
public sealed record StoreNotesDetails(StoreNoteDetails Care, StoreNoteDetails Delivery, StoreNoteDetails Returns);

/// <summary>One of them as it was written, null in a language nobody has written it in.</summary>
public sealed record StoreNoteDetails(string? Fa, string? Ar, string? En);

/// <summary>
/// A group's place: the group by its Persian name, whether it is switched on, and whether the store shows it now,
/// which it does once it has a bag of it (on the first page only beside another group).
/// </summary>
public sealed record StorePageGroup(Guid CategoryId, string Name, bool IsActive, bool IsShown, PhotoDetails? Photo);

/// <summary>
/// Reads the first page's places. Every change answers all of them, so the panel shows exactly what was saved.
/// </summary>
internal static class StorePagePlaces
{
    public static async Task<StorePageDetails> ReadAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        var photos = await InUse(db).ToListAsync(cancellationToken);
        var ofGroups = photos.Where(photo => photo.CategoryId is not null).ToDictionary(photo => photo.CategoryId!.Value);

        // A group switched off is on no page and offered no photo, but one it still has can be taken off here,
        // as an inactive bag's could be (ADR 0067 point 7).
        var withPhoto = ofGroups.Keys.ToList();
        var categories = await db.Categories.AsNoTracking()
            .Where(category => category.IsActive || withPhoto.Contains(category.Id))
            .OrderBy(category => category.Id)
            .ToListAsync(cancellationToken);

        var shelf = await StoreShelf.LoadAsync(db, number: null, cancellationToken);
        var shown = shelf.Models.Select(model => model.Group?.Id).OfType<Guid>().ToHashSet();
        var notes = await db.StoreNotes.AsNoTracking().ToListAsync(cancellationToken);
        var post = await db.PostCharges.AsNoTracking().SingleAsync(cancellationToken);

        return new StorePageDetails(
            At(StorePagePlace.Top),
            categories
                .Select(category => new StorePageGroup(
                    category.Id,
                    category.PersianName,
                    category.IsActive,
                    shown.Contains(category.Id),
                    ofGroups.TryGetValue(category.Id, out var photo) ? Details(photo) : null))
                .ToList(),
            At(StorePagePlace.Cutting),
            At(StorePagePlace.Sewing),
            At(StorePagePlace.Checking),
            new StoreNotesDetails(Note(StoreNoteKind.Care), Note(StoreNoteKind.Delivery), Note(StoreNoteKind.Returns)),
            new PostChargeDetails(post.Price.Amount, post.FreeFrom?.Amount, post.Revision));

        StoreNoteDetails Note(StoreNoteKind kind) => new(Text(kind, Locale.Fa), Text(kind, Locale.Ar), Text(kind, Locale.En));

        string? Text(StoreNoteKind kind, Locale locale) => notes.SingleOrDefault(note => note.Kind == kind && note.Locale == locale)?.Text;

        PhotoDetails? At(StorePagePlace place) => photos.SingleOrDefault(photo => photo.Place == place) is { } photo ? Details(photo) : null;
    }

    /// <summary>The photos on the page now, those taken off left out.</summary>
    public static IQueryable<StorePagePhoto> InUse(IAppDbContext db) =>
        db.StorePagePhotos.AsNoTracking().Where(photo => photo.RemovedAt == null);

    private static PhotoDetails Details(StorePagePhoto photo) =>
        new(photo.Id, photo.Width, photo.Height, ProductPhoto.WidthsOf(photo.Width));
}
