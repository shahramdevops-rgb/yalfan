using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>What a buyer asks of any bag before ordering it, the same answer for every one (task 11.5e, ADR 0095).</summary>
public enum StoreNoteKind
{
    /// <summary>How the bag is washed and looked after.</summary>
    Care,

    /// <summary>When it is sent, by what, and who pays for it.</summary>
    Delivery,

    /// <summary>Whether and until when it can be given back.</summary>
    Returns,
}

/// <summary>
/// One of the workshop's own texts on every bag's page, in one language (task 11.5e, ADR 0095), written once for the
/// whole store. A row for each text there is, so one not written has none: the store then shows the Persian, and
/// without that nothing at all.
/// </summary>
public sealed class StoreNote
{
    public const int TextMaxLength = 1000;

    private StoreNote()
    {
    }

    private StoreNote(StoreNoteKind kind, Locale locale, string text)
    {
        Kind = kind;
        Locale = locale;
        Text = text;
    }

    public StoreNoteKind Kind { get; private init; }

    public Locale Locale { get; private init; }

    /// <summary>In the lines it was typed in.</summary>
    public string Text { get; private set; } = null!;

    /// <summary>A text as it is kept, or null when it is empty, or why it cannot be used.</summary>
    public static Result<string?> Checked(string? text, Locale locale)
    {
        if (locale != Locale.Fa)
        {
            return StoreLanguage.Description(text, locale, TextMaxLength);
        }

        var persian = text?.Trim();
        return persian?.Length > TextMaxLength
            ? CatalogErrors.DescriptionTooLong
            : Result.Success(string.IsNullOrEmpty(persian) ? null : persian);
    }

    /// <summary>A text not there before, as <see cref="Checked"/> answered it.</summary>
    public static StoreNote Write(StoreNoteKind kind, Locale locale, string text)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not one of the store's texts.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        return new StoreNote(kind, locale, text);
    }

    /// <summary>Another text in its place, as <see cref="Checked"/> answered it.</summary>
    public void Change(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Text = text;
    }
}
