using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.GetStoreBag;

/// <summary>
/// One bag's page in the store, by the model's number (task 11.1, ADR 0060). A model the store
/// does not show answers as one that does not exist.
/// </summary>
public sealed record GetStoreBagQuery(string? Locale, int Number);

/// <summary>
/// A model as its page shows it: its group when that is active, its sizes in their order (only
/// those some shown bag is made in), and its patterns in the order they were added.
/// </summary>
public sealed record StoreBag(
    int Number,
    StoreText Name,
    StoreText? Description,
    StoreOption? Group,
    IReadOnlyList<StoreOption> Sizes,
    IReadOnlyList<StorePattern> Patterns);

/// <summary>
/// One fabric and colour of the model (a circle on its page, 11.0b), and the sizes it is shown
/// in, in the model's order; none for a model without sizes. <paramref name="Key"/> is the
/// pattern's, as in the catalog. <paramref name="Photos"/> are all of its photos, in the operator's
/// order, the first being the main one (ADR 0068).
/// </summary>
public sealed record StorePattern(
    int Key,
    StoreOption Fabric,
    StoreOption Colour,
    IReadOnlyList<StorePatternSize> Sizes,
    IReadOnlyList<StorePhoto> Photos);

/// <summary>
/// One size of a pattern: one bag. <paramref name="Key"/> is that bag's own number within the
/// model, so an address can name the pattern and the size in one short number that never changes.
/// </summary>
public sealed record StorePatternSize(Guid SizeId, int Key);

internal sealed class GetStoreBagHandler(IAppDbContext db) : IQueryHandler<GetStoreBagQuery, StoreBag>
{
    public async Task<Result<StoreBag>> Handle(GetStoreBagQuery query, CancellationToken cancellationToken)
    {
        var locale = StoreShelf.LocaleFrom(query.Locale);
        if (locale.IsFailure)
        {
            return locale.Error;
        }

        var shelf = await StoreShelf.LoadAsync(db, query.Number, cancellationToken);
        if (shelf.Models is not [var shown])
        {
            return CatalogErrors.StoreBagNotFound;
        }

        var model = shown.Model;
        var shownSizeIds = shown.Patterns.SelectMany(p => p.Bags).Select(b => b.SizeId).OfType<Guid>().ToHashSet();
        var sizes = shown.Sizes.Where(size => shownSizeIds.Contains(size.Id)).ToList();
        var sizeOrder = sizes.Select((size, index) => (size.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index);

        var patterns = shown.Patterns
            .Select(pattern => new StorePattern(
                pattern.Key,
                StoreShelf.Option(pattern.Fabric.Id, pattern.Fabric.Names, locale.Value),
                StoreShelf.Option(pattern.Colour.Id, pattern.Colour.Names, locale.Value),
                pattern.Bags
                    .Where(bag => bag.SizeId is not null)
                    .OrderBy(bag => sizeOrder[bag.SizeId!.Value])
                    .Select(bag => new StorePatternSize(bag.SizeId!.Value, bag.Number))
                    .ToList(),
                pattern.Photos.Select(StoreShelf.Photo).ToList()))
            .ToList();

        return new StoreBag(
            model.Number,
            StoreShelf.ModelName(model, locale.Value),
            StoreShelf.ModelDescription(model, locale.Value),
            shown.Group is { } group ? StoreShelf.Option(group.Id, group.Names, locale.Value) : null,
            sizes.Select(size => StoreShelf.Option(size.Id, size.Names, locale.Value)).ToList(),
            patterns);
    }
}
