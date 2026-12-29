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
/// A model as its page shows it: its group when that is active, its sizes in their order, every bag
/// being sold in each of them (task 11.4i), and its bags in the store in the order they were made.
/// <paramref name="Price"/> as in the catalog (ADR 0079). <paramref name="Measures"/> are those of a model
/// with no sizes; one with sizes has them on each (ADR 0081).
/// </summary>
public sealed record StoreBag(
    int Number,
    StoreText Name,
    StoreText? Description,
    StoreTag? Group,
    long? Price,
    MeasuresDetails? Measures,
    IReadOnlyList<StoreSize> Sizes,
    IReadOnlyList<StorePattern> Patterns);

/// <summary>
/// One of the model's bags in the store (a circle on its page, 11.0b). <paramref name="Key"/> is its
/// number in the model, as in the catalog; <paramref name="Fabric"/> null when the workshop has not said
/// it; <paramref name="Colours"/> guessed from its main photo (ADR 0069); <paramref name="IsSoldOut"/> as in the
/// catalog (ADR 0098). <paramref name="Photos"/> are all of its photos, in the operator's order, the first being
/// the main one (ADR 0068).
/// </summary>
public sealed record StorePattern(
    int Key,
    StoreOption? Fabric,
    IReadOnlyList<ColourFamily> Colours,
    bool IsSoldOut,
    IReadOnlyList<StorePhoto> Photos);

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
        var patterns = shown.Patterns
            .Select(pattern => new StorePattern(
                pattern.Key,
                pattern.Fabric is { } fabric ? StoreShelf.Option(fabric, locale.Value) : null,
                pattern.Colours,
                pattern.IsSoldOut,
                pattern.Photos.Select(StoreShelf.Photo).ToList()))
            .ToList();

        return new StoreBag(
            model.Number,
            StoreShelf.ModelName(model, locale.Value),
            StoreShelf.ModelDescription(model, locale.Value),
            shown.Group is { } group ? StoreShelf.Tag(group, locale.Value) : null,
            StoreShelf.Price(model, locale.Value),
            // Never beside the sizes': two saves in one instant may leave a model both (ADR 0081 point 9).
            shown.Sizes.Count == 0 ? StoreShelf.Measures(model.Measures) : null,
            shown.Sizes.Select(size => StoreShelf.Size(size, locale.Value)).ToList(),
            patterns);
    }
}
