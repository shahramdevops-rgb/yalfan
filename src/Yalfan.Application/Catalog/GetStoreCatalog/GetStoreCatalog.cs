using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.GetStoreCatalog;

/// <summary>
/// Every bag the store shows, in one answer, for its home and its lists (task 11.1, ADR 0060).
/// One answer and not pages: the workshop has tens of models, and the store's server keeps one
/// copy and searches, filters, sorts and pages it itself, so a visit costs no trip to the API.
/// </summary>
public sealed record GetStoreCatalogQuery(string? Locale);

/// <summary>
/// The shown bags, newest first, and the groups, fabrics and colours they use, for the filters,
/// each list in the order its items were added (their ids are time-ordered); the store sorts them
/// in its own language.
/// </summary>
public sealed record StoreCatalog(
    IReadOnlyList<StoreOption> Groups,
    IReadOnlyList<StoreOption> Fabrics,
    IReadOnlyList<StoreOption> Colours,
    IReadOnlyList<StoreBagSummary> Bags);

/// <summary>
/// A model as a list shows it: one card per pattern (11.0b). <paramref name="GroupId"/> and each
/// pattern's fabric and colour name an item of the catalog's lists.
/// </summary>
public sealed record StoreBagSummary(int Number, StoreText Name, Guid? GroupId, IReadOnlyList<StorePatternSummary> Patterns);

/// <summary>
/// One fabric and colour of a model. <paramref name="Key"/> names it in the store's address
/// (ADR 0060): short, and never changed. <paramref name="Photos"/> are its first two, or fewer: the
/// card's, and the one shown under the pointer (ADR 0068); its page answers them all.
/// </summary>
public sealed record StorePatternSummary(int Key, Guid FabricId, Guid ColourId, IReadOnlyList<StorePhoto> Photos);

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

        var groups = models
            .Where(m => m.Group is not null)
            .Select(m => m.Group!)
            .DistinctBy(group => group.Id)
            .OrderBy(group => group.Id)
            .Select(group => StoreShelf.Option(group.Id, group.Names, locale.Value))
            .ToList();

        var patterns = models.SelectMany(m => m.Patterns).ToList();

        var fabrics = patterns
            .Select(p => p.Fabric)
            .DistinctBy(fabric => fabric.Id)
            .OrderBy(fabric => fabric.Id)
            .Select(fabric => StoreShelf.Option(fabric.Id, fabric.Names, locale.Value))
            .ToList();

        var colours = patterns
            .Select(p => p.Colour)
            .DistinctBy(colour => colour.Id)
            .OrderBy(colour => colour.Id)
            .Select(colour => StoreShelf.Option(colour.Id, colour.Names, locale.Value))
            .ToList();

        var bags = models
            .Select(m => new StoreBagSummary(
                m.Model.Number,
                StoreShelf.ModelName(m.Model, locale.Value),
                m.Group?.Id,
                m.Patterns
                    .Select(p => new StorePatternSummary(
                        p.Key, p.Fabric.Id, p.Colour.Id, p.Photos.Take(CardPhotos).Select(StoreShelf.Photo).ToList()))
                    .ToList()))
            .ToList();

        return new StoreCatalog(groups, fabrics, colours, bags);
    }
}
