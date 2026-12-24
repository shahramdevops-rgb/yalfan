using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// A model's name and description in one language. Product text lives in these rows, never in a
/// single Persian column (ADR 0006). Every model has its Persian row; Arabic and English are optional,
/// typed in the store's part of its page (ADR 0084).
/// </summary>
public sealed class ProductTranslation
{
    private ProductTranslation()
    {
    }

    internal ProductTranslation(Locale locale, string name, string? description)
    {
        Locale = locale;
        Name = name;
        Description = description;
    }

    public Locale Locale { get; private set; }

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    internal void Change(string name, string? description)
    {
        Name = name;
        Description = description;
    }
}
