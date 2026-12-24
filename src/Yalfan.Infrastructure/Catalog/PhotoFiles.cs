using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetVips;
using Yalfan.Application.Catalog;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Infrastructure.Catalog;

/// <summary>
/// The photos' files on disk (ADR 0067), a folder per photo named by its id: <c>original.jpg</c> as it
/// was sent, and <c>360.avif</c>, <c>360.jpg</c> and so on, made from it with libvips.
/// <list type="bullet">
/// <item>The copies carry none of the camera's data, such as where the photo was taken, and are the
/// right way up and in sRGB. The original keeps all of it, so it is never given to anyone.</item>
/// <item>One photo is worked on at a time, so ten sent together take turns rather than the server's
/// memory and every core at once.</item>
/// </list>
/// </summary>
internal sealed class PhotoFiles : IPhotoFiles, IDisposable
{
    /// <summary>
    /// Above a phone's 108-megapixel photo: a file of a few kilobytes can claim to be far larger and
    /// fill the memory once opened.
    /// </summary>
    private const long MaxPixels = 120_000_000;

    /// <summary>libvips' own largest height: a photo is fitted by its width alone.</summary>
    private const int AnyHeight = 10_000_000;

    // Measured on the workshop's photos (ADR 0067): at these two the copies look like the original
    // beside it, and an AVIF weighs half of a JPEG.
    private const int AvifQuality = 50;
    private const int JpegQuality = 80;

    private readonly string _directory;
    private readonly ILogger<PhotoFiles> _logger;
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);

    public PhotoFiles(IOptions<PhotoOptions> options, IHostEnvironment environment, ILogger<PhotoFiles> logger)
    {
        _directory = DirectoryOf(options.Value, environment);
        _logger = logger;

        // One core is left for everyone else's requests, and no picture is kept after its own work.
        NetVips.NetVips.Concurrency = Math.Max(1, Environment.ProcessorCount - 1);
        Cache.Max = 0;
    }

    public async Task<Result<SavedPhoto>> SaveAsync(Guid id, ReadOnlyMemory<byte> picture, CancellationToken cancellationToken)
    {
        if (ExtensionOf(picture.Span) is not { } extension)
        {
            return CatalogErrors.PhotoUnreadable;
        }

        await _oneAtATime.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() => Make(id, WholeArray(picture), extension), cancellationToken);
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    public void Remove(Guid id)
    {
        var folder = FolderOf(id);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    public string? Find(Guid id, int width, PhotoFormat format)
    {
        var path = Path.Combine(FolderOf(id), CopyName(width, format));
        return File.Exists(path) ? path : null;
    }

    public void Dispose() => _oneAtATime.Dispose();

    /// <summary>The picture as libvips takes it, copied only when it is a part of a larger array.</summary>
    private static byte[] WholeArray(ReadOnlyMemory<byte> picture) =>
        MemoryMarshal.TryGetArray(picture, out var segment) && segment.Count == segment.Array!.Length
            ? segment.Array
            : picture.ToArray();

    private Result<SavedPhoto> Make(Guid id, byte[] picture, string extension)
    {
        var read = Read(picture);
        if (read.IsFailure)
        {
            return read.Error;
        }

        var (dimensions, copied) = read.Value;
        using var largest = copied;
        var colours = GuessColours(largest);

        // Made beside its place and moved there whole, so a photo is never found half made.
        var folder = FolderOf(id);
        var making = folder + ".making";
        try
        {
            Directory.CreateDirectory(making);
            File.WriteAllBytes(Path.Combine(making, $"original.{extension}"), picture);

            foreach (var width in ProductPhoto.WidthsOf(dimensions.Width))
            {
                using var copy = largest.ThumbnailImage(width, height: AnyHeight, size: Enums.Size.Down);
                copy.Heifsave(
                    Path.Combine(making, CopyName(width, PhotoFormat.Avif)),
                    q: AvifQuality,
                    compression: Enums.ForeignHeifCompression.Av1,
                    keep: Enums.ForeignKeep.None);
                copy.Jpegsave(
                    Path.Combine(making, CopyName(width, PhotoFormat.Jpeg)),
                    q: JpegQuality,
                    optimizeCoding: true,
                    interlace: true,
                    keep: Enums.ForeignKeep.None);
            }

            PhotoFolder.MoveIntoPlace(making, folder, id, _logger);
            return new SavedPhoto(dimensions.Width, dimensions.Height, colours);
        }
        finally
        {
            if (Directory.Exists(making))
            {
                Directory.Delete(making, recursive: true);
            }
        }
    }

    /// <summary>The picture's size and its largest copy, in memory, from which the others are made.</summary>
    private static Result<((int Width, int Height) Dimensions, Image Largest)> Read(byte[] picture)
    {
        try
        {
            // The header alone, until the copy below reads the pixels. A file cut off on the way is
            // refused, not shown with a grey half: libvips' thumbnail straight from the file does not
            // keep to that (seen in 8.18), so the picture is opened first.
            using var opened = Image.NewFromBuffer(picture, access: Enums.Access.Sequential, failOn: Enums.FailOn.Truncated);
            if ((long)opened.Width * opened.Height > MaxPixels)
            {
                return CatalogErrors.PhotoTooLarge;
            }

            // A phone held upright often stores the photo on its side and says so; the copies are
            // turned by libvips.
            var onItsSide = opened.Contains("orientation") && opened.Get("orientation") is int and >= 5 and <= 8;
            (int Width, int Height) dimensions = onItsSide ? (opened.Height, opened.Width) : (opened.Width, opened.Height);

            using var copy = opened.ThumbnailImage(
                ProductPhoto.WidthsOf(dimensions.Width)[^1], height: AnyHeight, size: Enums.Size.Down, outputProfile: "srgb");

            // A picture cut out with no ground gets a white one: a JPEG has no transparency.
            using var opaque = copy.HasAlpha() ? copy.Flatten(background: [255.0, 255.0, 255.0]) : copy.Copy();
            return (dimensions, opaque.CopyMemory());
        }
        catch (VipsException)
        {
            return CatalogErrors.PhotoUnreadable;
        }
    }

    /// <summary>
    /// The colours of the bag in the photo (ADR 0069), read from a small copy of it: a print's flowers are
    /// still a few pixels wide there, and the guess takes milliseconds.
    /// <para>
    /// No guess rather than no photo: a picture <see cref="Read"/> has opened is a good photo, and a guess
    /// only a hint the operator puts right (11.4i), so one libvips cannot turn is kept with no colour.
    /// </para>
    /// </summary>
    private static IReadOnlyList<ColourFamily> GuessColours(Image largest)
    {
        try
        {
            using var small = largest.ThumbnailImage(PhotoColours.SampleSize, height: PhotoColours.SampleSize);

            // Three bands of bytes whatever was sent: a grey JPEG has one, a PNG may have sixteen bits.
            using var srgb = small.Colourspace(Enums.Interpretation.Srgb);
            using var three = srgb.ExtractBand(0, n: 3);
            using var bytes = three.Cast(Enums.BandFormat.Uchar);
            return PhotoColours.Guess(bytes.Width, bytes.Height, bytes.WriteToMemory<byte>());
        }
        catch (VipsException)
        {
            return [];
        }
    }

    /// <summary>
    /// What the file is, by its first bytes, never by its name: libvips opens dozens of formats, and
    /// a stranger's file must reach only the three readers a photo needs.
    /// </summary>
    private static string? ExtensionOf(ReadOnlySpan<byte> picture)
    {
        if (picture.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "jpg";
        }

        if (picture.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "png";
        }

        return picture.Length > 12 && picture.StartsWith("RIFF"u8) && picture[8..].StartsWith("WEBP"u8) ? "webp" : null;
    }

    /// <summary>The photos' folder, as the API and the restore of the photos (ADR 0075) both find it.</summary>
    internal static string DirectoryOf(PhotoOptions options, IHostEnvironment environment) =>
        Path.GetFullPath(options.Directory, environment.ContentRootPath);

    /// <summary>A photo's folder, named by its id alone; one being made is this with <c>.making</c> (ADR 0067).</summary>
    internal static string FolderOf(string directory, Guid id) => Path.Combine(directory, id.ToString("D"));

    private string FolderOf(Guid id) => FolderOf(_directory, id);

    private static string CopyName(int width, PhotoFormat format) =>
        string.Create(CultureInfo.InvariantCulture, $"{width}.{(format == PhotoFormat.Avif ? "avif" : "jpg")}");
}
