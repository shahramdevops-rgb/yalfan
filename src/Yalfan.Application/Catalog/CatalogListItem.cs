using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog;

/// <summary>
/// A category, fabric or print in its own list screen: its id, Persian name, whether it is active (ADR 0022), and
/// its name on the store's Arabic and English pages (ADR 0084). Separate from
/// <see cref="CatalogOptionSummary"/>, which production uses too, where no other language is seen.
/// </summary>
public sealed record CatalogListItem(Guid Id, string Name, bool IsActive, NameTranslations Translations)
{
    internal static CatalogListItem Of(Category category) =>
        new(category.Id, category.PersianName, category.IsActive, new(category.NameIn(Locale.Ar), category.NameIn(Locale.En)));

    internal static CatalogListItem Of(Fabric fabric) =>
        new(fabric.Id, fabric.PersianName, fabric.IsActive, new(fabric.NameIn(Locale.Ar), fabric.NameIn(Locale.En)));

    internal static CatalogListItem Of(Print print) =>
        new(print.Id, print.PersianName, print.IsActive, new(print.NameIn(Locale.Ar), print.NameIn(Locale.En)));
}

/// <summary>A name in the store's other languages, each null while the store shows the Persian (ADR 0084).</summary>
public sealed record NameTranslations(string? Ar, string? En);
