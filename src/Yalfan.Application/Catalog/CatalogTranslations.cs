using Microsoft.EntityFrameworkCore;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog;

/// <summary>What the changes of a text in the store's other languages share (ADR 0084).</summary>
internal static class CatalogTranslations
{
    /// <summary>
    /// The language in the path: Arabic or English. The Persian text has routes of its own, so it is as unknown
    /// here as a language the store does not have.
    /// </summary>
    public static Result<Locale> LocaleFrom(string? code)
    {
        var locale = StoreShelf.LocaleFrom(code);
        return locale.IsSuccess && locale.Value == Locale.Fa ? CatalogErrors.StoreLocaleUnknown : locale;
    }

    /// <summary>
    /// Whether another item of the list has this name in this language, «Tote» and «tote» being the same to a
    /// buyer. Read and compared here, not in the database: a list has tens of names.
    /// </summary>
    public static async Task<bool> IsTakenAsync(
        IQueryable<NameTranslation> others,
        string? name,
        Locale locale,
        CancellationToken cancellationToken)
    {
        if (name is null)
        {
            return false;
        }

        var names = await others.Where(other => other.Locale == locale).Select(other => other.Name).ToListAsync(cancellationToken);
        return names.Contains(name, StringComparer.OrdinalIgnoreCase);
    }
}
