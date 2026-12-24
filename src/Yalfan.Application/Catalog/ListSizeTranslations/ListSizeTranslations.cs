using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.ListSizeTranslations;

/// <summary>
/// What the sizes' names were already typed as in one of the store's other languages, over all the models
/// (task 11.5c, ADR 0084): sizes belong to each model, but «بزرگ» is «Large» on every one, so the form of the
/// next model offers it.
/// </summary>
public sealed record ListSizeTranslationsQuery(string? Locale);

/// <summary>A size's Persian name and what the newest size of that name is called in the language asked for.</summary>
public sealed record SizeTranslationOffer(string Name, string Translation);

internal sealed class ListSizeTranslationsHandler(IAppDbContext db)
    : IQueryHandler<ListSizeTranslationsQuery, IReadOnlyList<SizeTranslationOffer>>
{
    public async Task<Result<IReadOnlyList<SizeTranslationOffer>>> Handle(
        ListSizeTranslationsQuery query,
        CancellationToken cancellationToken)
    {
        var locale = CatalogTranslations.LocaleFrom(query.Locale);
        if (locale.IsFailure)
        {
            return locale.Error;
        }

        var sizes = await db.Products.AsNoTracking()
            .SelectMany(product => product.Sizes)
            .Where(size => size.Names.Any(name => name.Locale == locale.Value))
            .ToListAsync(cancellationToken);

        // Of two words for one size, the newest size's (ids are time-ordered).
        return sizes
            .GroupBy(size => size.PersianName, StringComparer.Ordinal)
            .Select(same => new SizeTranslationOffer(same.Key, same.MaxBy(size => size.Id)!.NameIn(locale.Value)!))
            .OrderBy(offer => offer.Name, StringComparer.Ordinal)
            .ToList();
    }
}
