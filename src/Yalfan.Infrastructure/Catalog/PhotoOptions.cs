namespace Yalfan.Infrastructure.Catalog;

/// <summary>Where the photos' files are kept (ADR 0067): a folder of its own, on the server a volume.</summary>
public sealed class PhotoOptions
{
    public const string SectionName = "Photos";

    /// <summary>Absolute, or read from the API's own folder, as in Development.</summary>
    public string Directory { get; set; } = string.Empty;
}
