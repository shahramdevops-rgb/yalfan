using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>The checks every Persian catalog name goes through, in one place.</summary>
internal static class CatalogText
{
    /// <summary>The normalized name, or why it cannot be used.</summary>
    public static Result<string> PersianName(string? value, int maxLength)
    {
        var name = PersianText.Normalize(value);

        if (name.Length == 0)
        {
            return CatalogErrors.NameRequired;
        }

        if (name.Length > maxLength)
        {
            return CatalogErrors.NameTooLong;
        }

        return name;
    }

    public static string PersianOf(IEnumerable<NameTranslation> names) =>
        names.Single(name => name.Locale == Locale.Fa).Name;

    /// <summary>Changes the Persian name in place, so the audit records it as one changed field.</summary>
    public static Result Rename(IEnumerable<NameTranslation> names, string? value, int maxLength)
    {
        var name = PersianName(value, maxLength);
        if (name.IsFailure)
        {
            return name.Error;
        }

        names.Single(n => n.Locale == Locale.Fa).Rename(name.Value);
        return Result.Success();
    }

    /// <summary>
    /// The name in one of the store's other languages, or none when it is empty (ADR 0084). One already there is
    /// changed in place, so the audit records it as one changed field.
    /// </summary>
    public static Result Translate(List<NameTranslation> names, Locale locale, string? value, int maxLength)
    {
        var name = StoreLanguage.Name(value, locale, maxLength);
        if (name.IsFailure)
        {
            return name.Error;
        }

        Put(names, locale, name.Value);
        return Result.Success();
    }

    /// <summary>Puts a checked name in, in place of the one there, or takes it out when there is none.</summary>
    public static void Put(List<NameTranslation> names, Locale locale, string? name)
    {
        var row = names.SingleOrDefault(n => n.Locale == locale);
        if (name is null)
        {
            if (row is not null)
            {
                names.Remove(row);
            }
        }
        else if (row is null)
        {
            names.Add(new NameTranslation(locale, name));
        }
        else
        {
            row.Rename(name);
        }
    }

    public static string? NameIn(IEnumerable<NameTranslation> names, Locale locale) =>
        names.SingleOrDefault(name => name.Locale == locale)?.Name;
}
