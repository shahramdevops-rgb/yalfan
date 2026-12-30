using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.GetStoreCatalog;

/// <summary>
/// Every bag the store shows, in one answer, for its home and its lists (task 11.1, ADR 0060).
/// One answer and not pages: the workshop has tens of models, and the store's server keeps one
/// copy and searches, filters, sorts and pages it itself, so a visit costs no trip to the API.
/// </summary>
public sealed record GetStoreCatalogQuery(string? Locale);

/// <summary>
/// The shown bags, newest first, and the groups, fabrics, prints and colours they use, for the filters: the
/// groups, fabrics and prints in the order they were added (by their numbers, the fabrics by their time-ordered ids),
/// the store sorting them in its own language; the colours by their code (ADR 0069), in the fixed order of the thirteen, each
/// frontend having its own words for them. <paramref name="Page"/> is the first page's photos of the workshop's own, and
/// <paramref name="Notes"/> its texts on every bag's page, here and not on each bag since they are the same for all;
/// <paramref name="Post"/> what the post costs, on the Persian pages alone, as a price is (ADR 0060 point 15).
/// </summary>
public sealed record StoreCatalog(
    StorePage Page,
    StoreNotes Notes,
    StorePost? Post,
    IReadOnlyList<StoreGroup> Groups,
    IReadOnlyList<StoreOption> Fabrics,
    IReadOnlyList<StoreTag> Prints,
    IReadOnlyList<ColourFamily> Colours,
    IReadOnlyList<StoreBagSummary> Bags);

/// <summary>
/// The workshop's own photos on the store's first page (task 11.4h, ADR 0087), beside each group's own: the top
/// one, and one of each of its three steps, which the story's page shows too. Null where it has put none.
/// </summary>
public sealed record StorePage(StorePhoto? Top, StorePhoto? Cutting, StorePhoto? Sewing, StorePhoto? Checking);

/// <summary>
/// The workshop's texts on every bag's page (task 11.5e, ADR 0095): how it is washed, how it is sent, and until when it
/// can be given back. Each in the asked language, or in Persian while it is not written in it; null where there is
/// neither, and the page then says nothing of it.
/// </summary>
public sealed record StoreNotes(StoreText? Care, StoreText? Delivery, StoreText? Returns);

/// <summary>
/// What the post costs a buyer, in Rial, and from what purchase on it is free, or null for never (task 12.2, ADR 0100). The store
/// says it in a sentence of its own under the workshop's text on delivery.
/// </summary>
public sealed record StorePost(long Price, long? FreeFrom);

/// <summary>
/// A model as a list shows it: one card per pattern (11.0b). <paramref name="GroupNumber"/> and each
/// pattern's fabric and prints name an item of the catalog's lists. <paramref name="Price"/> is in Rial, the same for
/// all its patterns; null until the workshop has typed it, and always in Arabic and English (ADR 0079).
/// </summary>
public sealed record StoreBagSummary(
    int Number,
    StoreText Name,
    int? GroupNumber,
    long? Price,
    IReadOnlyList<StorePatternSummary> Patterns);

/// <summary>
/// One of a model's bags in the store (task 11.4i). <paramref name="Key"/> is its number in the model,
/// which names it in the store's address and in the code said on the telephone: short, and never given to
/// another. <paramref name="FabricId"/> is null when the workshop has not said what it is made of;
/// <paramref name="PrintNumbers"/> are the prints a buyer finds it by, none to three, on no page's words (ADR 0085);
/// <paramref name="Colours"/> are guessed from its main photo (ADR 0069), up to three, most first;
/// <paramref name="IsSoldOut"/> says it cannot be bought now, though it is shown (ADR 0098).
/// <paramref name="Photos"/> are its first two, or one: the card's, and the one shown under the pointer
/// (ADR 0068); its page answers them all.
/// </summary>
public sealed record StorePatternSummary(
    int Key,
    Guid? FabricId,
    IReadOnlyList<int> PrintNumbers,
    IReadOnlyList<ColourFamily> Colours,
    bool IsSoldOut,
    IReadOnlyList<StorePhoto> Photos);

internal sealed class GetStoreCatalogHandler(IAppDbContext db) : IQueryHandler<GetStoreCatalogQuery, StoreCatalog>
{
    /// <summary>A card's photos: the main one, and the next, shown under the pointer.</summary>
    private const int CardPhotos = 2;

    public async Task<Result<StoreCatalog>> Handle(GetStoreCatalogQuery query, CancellationToken cancellationToken)
    {
        var locale = StoreShelf.LocaleFrom(query.Locale);
        if (locale.IsFailure)
        {
            return locale.Error;
        }

        var shelf = await StoreShelf.LoadAsync(db, number: null, cancellationToken);
        var models = shelf.Models;

        // Of a group the store does not show, its photo is never named, as a hidden model's are not (ADR 0068).
        var pagePhotos = await StorePagePlaces.InUse(db).ToListAsync(cancellationToken);
        var page = new StorePage(
            PagePhoto(StorePagePlace.Top),
            PagePhoto(StorePagePlace.Cutting),
            PagePhoto(StorePagePlace.Sewing),
            PagePhoto(StorePagePlace.Checking));

        var written = await db.StoreNotes.AsNoTracking().ToListAsync(cancellationToken);
        var notes = new StoreNotes(Note(StoreNoteKind.Care), Note(StoreNoteKind.Delivery), Note(StoreNoteKind.Returns));

        var charge = locale.Value == Locale.Fa ? await db.PostCharges.AsNoTracking().SingleAsync(cancellationToken) : null;
        var post = charge is null ? null : new StorePost(charge.Price.Amount, charge.FreeFrom?.Amount);

        var groups = models
            .Where(m => m.Group is not null)
            .Select(m => m.Group!)
            .DistinctBy(group => group.Id)
            .OrderBy(group => group.Number)
            .Select(group => new StoreGroup(
                group.Number,
                group.AddressWord,
                StoreShelf.Name(group.Names, locale.Value),
                PagePhoto(StorePagePlace.Group, group.Id)))
            .ToList();

        var patterns = models.SelectMany(m => m.Patterns).ToList();

        var fabrics = patterns
            .Where(p => p.Fabric is not null)
            .Select(p => p.Fabric!)
            .DistinctBy(fabric => fabric.Id)
            .OrderBy(fabric => fabric.Id)
            .Select(fabric => StoreShelf.Option(fabric, locale.Value))
            .ToList();

        var prints = patterns
            .SelectMany(p => p.Prints)
            .DistinctBy(print => print.Id)
            .OrderBy(print => print.Number)
            .Select(print => StoreShelf.Tag(print, locale.Value))
            .ToList();

        var colours = patterns.SelectMany(p => p.Colours).Distinct().Order().ToList();

        var bags = models
            .Select(m => new StoreBagSummary(
                m.Model.Number,
                StoreShelf.ModelName(m.Model, locale.Value),
                m.Group?.Number,
                StoreShelf.Price(m.Model, locale.Value),
                m.Patterns
                    .Select(p => new StorePatternSummary(
                        p.Key,
                        p.Fabric?.Id,
                        p.Prints.Select(print => print.Number).ToList(),
                        p.Colours,
                        p.IsSoldOut,
                        p.Photos.Take(CardPhotos).Select(StoreShelf.Photo).ToList()))
                    .ToList()))
            .ToList();

        return new StoreCatalog(page, notes, post, groups, fabrics, prints, colours, bags);

        StorePhoto? PagePhoto(StorePagePlace place, Guid? categoryId = null) =>
            pagePhotos.SingleOrDefault(photo => photo.Place == place && photo.CategoryId == categoryId) is { } photo
                ? StoreShelf.Photo(photo)
                : null;

        StoreText? Note(StoreNoteKind kind)
        {
            var row = written.SingleOrDefault(note => note.Kind == kind && note.Locale == locale.Value)
                ?? written.SingleOrDefault(note => note.Kind == kind && note.Locale == Locale.Fa);
            return row is null ? null : new StoreText(row.Text, row.Locale);
        }
    }
}
