using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// The text of the catalog in the store's other languages, Arabic and English (task 11.5c, ADR 0084): each
/// optional, the Persian showing until it is typed (ADR 0060). Typed on the workshop's Persian keyboards,
/// so each language is put right, or refused, where that keyboard would spoil it.
/// </summary>
public static class StoreLanguage
{
    /// <summary>The languages typed beside the Persian, in the order the panel shows them.</summary>
    public static readonly IReadOnlyList<Locale> Others = [Locale.Ar, Locale.En];

    /// <summary>A name on one line, or null when it is empty, or why it cannot be used.</summary>
    public static Result<string?> Name(string? value, Locale locale, int maxLength)
    {
        var name = string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return Checked(name, locale, maxLength, CatalogErrors.NameTooLong);
    }

    /// <summary>A longer text, its lines kept, or null when it is empty, or why it cannot be used.</summary>
    public static Result<string?> Description(string? value, Locale locale, int maxLength) =>
        Checked((value ?? string.Empty).Trim(), locale, maxLength, CatalogErrors.DescriptionTooLong);

    /// <summary>
    /// Whether a text can stand on an English page: with a letter, digit or mark of the Arabic script in it, it
    /// was typed with the keyboard left on Persian, or is not a translation.
    /// </summary>
    public static bool IsEnglish(string? value) => value is null || !value.Any(IsArabicScript);

    private static Result<string?> Checked(string text, Locale locale, int maxLength, Error tooLong)
    {
        if (locale == Locale.Fa)
        {
            throw new ArgumentException("The Persian text is the item's own, not a translation.", nameof(locale));
        }

        if (text.Length == 0)
        {
            return Result.Success<string?>(null);
        }

        if (text.Length > maxLength)
        {
            return tooLong;
        }

        if (locale == Locale.En && !IsEnglish(text))
        {
            return CatalogErrors.TextNotEnglish;
        }

        return locale == Locale.Ar ? WithArabicLetters(text) : text;
    }

    /// <summary>
    /// A Persian keyboard has neither the Arabic yeh nor its kaf: the opposite of <see cref="PersianText"/>.
    /// The alef maksura («ى») is left as typed, since only an Arabic keyboard types it.
    /// </summary>
    private static string WithArabicLetters(string text) => text.Replace('ی', 'ي').Replace('ک', 'ك');

    /// <summary>The blocks of Unicode the Arabic and Persian letters, digits and marks are in.</summary>
    private static bool IsArabicScript(char c) =>
        c is (>= '\u0600' and <= '\u06FF')
            or (>= '\u0750' and <= '\u077F')
            or (>= '\u08A0' and <= '\u08FF')
            or (>= '\uFB50' and <= '\uFDFF')
            or (>= '\uFE70' and <= '\uFEFC');
}
