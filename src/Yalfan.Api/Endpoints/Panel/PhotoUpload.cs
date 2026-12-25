using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// Reads a photo sent by the panel (ADR 0067 point 17): the file itself is the body, not a form, since one file
/// and the ids in the path need none. What it is, is read from its bytes, so its declared type is always
/// <see cref="ContentType"/>.
/// </summary>
internal static class PhotoUpload
{
    public const string ContentType = "application/octet-stream";

    /// <summary>
    /// The heaviest photo taken, 25 MB: a phone's largest JPEG is about 15. Under the server's own
    /// limit of 30 MB, so what is a little too heavy is refused with a code the panel has words for.
    /// </summary>
    private const int MaxBytes = 25 * 1024 * 1024;

    /// <summary>The whole file in memory, never more than the limit whatever its length was said to be.</summary>
    public static async Task<Result<ReadOnlyMemory<byte>>> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > MaxBytes)
        {
            return CatalogErrors.PhotoTooLarge;
        }

        using var picture = new MemoryStream((int)(request.ContentLength ?? 0));
        var buffer = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (picture.Length + read > MaxBytes)
            {
                return CatalogErrors.PhotoTooLarge;
            }

            picture.Write(buffer, 0, read);
        }

        // The stream's own memory, not a copy of it: two photos' worth would be held for one.
        return new ReadOnlyMemory<byte>(picture.GetBuffer(), 0, (int)picture.Length);
    }
}
