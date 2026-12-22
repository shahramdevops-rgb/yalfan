using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog;

/// <summary>The two formats a photo is made in (ADR 0067): AVIF, half the weight, and JPEG, which everything opens.</summary>
public enum PhotoFormat
{
    Avif,
    Jpeg,
}

/// <summary>
/// A photo just stored: its own size in pixels, the way up it is seen, and the colours guessed from it
/// (ADR 0069), most first, which nothing keeps yet (11.4i); none when libvips could not read it for the guess.
/// </summary>
public sealed record SavedPhoto(int Width, int Height, IReadOnlyList<ColourFamily> Colours);

/// <summary>
/// The photos' files, outside the database (ADR 0067): each photo's original, never given to
/// anyone, and the copies made from it in <see cref="Domain.Catalog.ProductPhoto.WidthsOf"/> and in
/// both formats.
/// </summary>
public interface IPhotoFiles
{
    /// <summary>
    /// Makes every copy of the picture and stores them with it under <paramref name="id"/>, all or
    /// none, and guesses its colours. Refused when it is not a picture the store can use.
    /// </summary>
    Task<Result<SavedPhoto>> SaveAsync(Guid id, ReadOnlyMemory<byte> picture, CancellationToken cancellationToken);

    /// <summary>Deletes every file of the photo, the original too. One with no files is already gone.</summary>
    void Remove(Guid id);

    /// <summary>The path of one copy, or null when there is none.</summary>
    string? Find(Guid id, int width, PhotoFormat format);
}
