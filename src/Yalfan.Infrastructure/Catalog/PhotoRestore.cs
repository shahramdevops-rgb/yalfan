using System.Formats.Tar;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Yalfan.Application.Common;

namespace Yalfan.Infrastructure.Catalog;

/// <summary>
/// Gives back the photos the database uses whose folder is missing (ADR 0075): the API's
/// <c>restore-photos</c> command, run by scripts/restore.ps1 after a database is restored, or alone
/// when a photo's folder is lost while the database is whole. The backups are decrypted on the
/// developer's machine, where the private key is, and each photo's tar comes here on standard input,
/// in memory, never written to a file but as the photo's own files.
/// <para>
/// Only a photo the database uses (its row not taken off) and whose folder is missing is written, so a
/// photo someone asked to be taken off never comes back, and a photo already in place is never written
/// over. Each comes checked against the SHA-256 its manifest gave, its tar holding nothing but the files
/// the API makes, as many as the manifest counted; it is written beside its place and moved there whole,
/// as the API makes one (ADR 0067), with the times the tar kept, as the API's own user.
/// </para>
/// <para>
/// The stream: the line <c>yalfan-photos 1</c>; for each photo the line
/// <c>photo &lt;id&gt; &lt;files&gt; &lt;bytes&gt; &lt;tar's SHA-256&gt;</c> and that many bytes of its
/// tar; then the line <c>end</c>. A stream that stops before it keeps the photos already given back.
/// </para>
/// </summary>
public static partial class PhotoRestore
{
    /// <summary>The stream's first line, and its version.</summary>
    public const string StreamHeader = "yalfan-photos 1";

    /// <summary>The stream's last line: without it the stream was cut off on its way.</summary>
    public const string StreamEnd = "end";

    /// <summary>
    /// A photo's tar at most: a 25 MB original (ADR 0067 point 15) with its copies is far below it, and
    /// a longer one is no photo's, so the stream stops rather than take it into memory.
    /// </summary>
    public const int MaxPhotoBytes = 256 * 1024 * 1024;

    private const int MaxLineBytes = 200;

    /// <summary>The photos the database uses whose folder is missing: a gap the panel and the store show.</summary>
    public static async Task<IReadOnlyList<Guid>> MissingAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);

        var directory = DirectoryOf(services);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var inUse = await db.ProductPhotos.AsNoTracking()
            .Where(photo => photo.RemovedAt == null)
            .Select(photo => photo.Id)
            .ToListAsync(cancellationToken);
        return [.. inUse
            .Where(id => !Directory.Exists(PhotoFiles.FolderOf(directory, id)))
            .OrderBy(id => id.ToString("D"), StringComparer.Ordinal)];
    }

    /// <summary>
    /// Reads the stream and gives back each photo in it that is still missing. A photo that is refused
    /// is said with its reason and the next one read; a stream that is not one, or stops, ends the run.
    /// Throws only on an unexpected failure, such as a folder it may not write.
    /// </summary>
    public static async Task<PhotoRestoreReport> RunAsync(IServiceProvider services, Stream input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(input);

        var directory = DirectoryOf(services);
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(PhotoRestore));
        var wanted = (await MissingAsync(services, cancellationToken)).ToHashSet();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        var givenBack = new List<Guid>();
        var refused = new List<RefusedPhoto>();
        var skipped = new List<Guid>();
        string? stopped = null;

        await using var stream = new BufferedStream(input, 65536);
        if (await ReadLineAsync(stream, cancellationToken) != StreamHeader)
        {
            stopped = $"the stream does not begin with the line '{StreamHeader}'";
        }

        while (stopped is null)
        {
            var line = await ReadLineAsync(stream, cancellationToken);
            if (line == StreamEnd)
            {
                break;
            }

            if (line is null)
            {
                stopped = "the stream stopped before its last line";
                break;
            }

            if (Frame.Parse(line) is not { } frame)
            {
                stopped = "a line that is no photo's came where a photo's was expected";
                break;
            }

            var tar = new byte[frame.Bytes];
            try
            {
                await stream.ReadExactlyAsync(tar, cancellationToken);
            }
            catch (EndOfStreamException)
            {
                stopped = $"the stream stopped inside the photo {frame.Id}";
                break;
            }

            var (outcome, reason) = await GiveBackAsync(directory, db, logger, wanted, frame, tar, cancellationToken);
            switch (outcome)
            {
                case Outcome.GivenBack:
                    givenBack.Add(frame.Id);
                    wanted.Remove(frame.Id);
                    break;
                case Outcome.Skipped:
                    skipped.Add(frame.Id);
                    break;
                default:
                    refused.Add(new RefusedPhoto(frame.Id, reason!));
                    break;
            }
        }

        return new PhotoRestoreReport(givenBack, refused, skipped, stopped, await MissingAsync(services, cancellationToken));
    }

    private enum Outcome
    {
        GivenBack,

        /// <summary>The database no longer needs it given back: in place already, or taken off.</summary>
        Skipped,
        Refused,
    }

    /// <summary>What became of one photo, and why when it is refused.</summary>
    private static async Task<(Outcome Outcome, string? Reason)> GiveBackAsync(
        string directory, IAppDbContext db, ILogger logger, HashSet<Guid> wanted, Frame frame, byte[] tar, CancellationToken cancellationToken)
    {
        var sum = Convert.ToHexStringLower(SHA256.HashData(tar));
        if (sum != frame.Sha256)
        {
            return (Outcome.Refused, $"its tar's SHA-256 is {sum} where its manifest says {frame.Sha256}");
        }

        if (!wanted.Contains(frame.Id))
        {
            return (Outcome.Skipped, null);
        }

        var (files, problem) = ReadTar(frame, tar);
        if (problem is not null)
        {
            return (Outcome.Refused, problem);
        }

        var folder = PhotoFiles.FolderOf(directory, frame.Id);
        var making = folder + ".making";
        try
        {
            // Left by a restore that stopped half way: a photo in use is never being made by the API,
            // whose new photos have new ids.
            if (Directory.Exists(making))
            {
                Directory.Delete(making, recursive: true);
            }

            Directory.CreateDirectory(making);
            foreach (var file in files)
            {
                var path = Path.Combine(making, file.Name);
                await File.WriteAllBytesAsync(path, file.Data, cancellationToken);
                File.SetLastWriteTimeUtc(path, file.Modified.UtcDateTime);
            }

            // Asked again just before it is moved into place: a photo taken off in the panel while the
            // stream ran, or put in place by another run, is left as it is.
            var inUse = await db.ProductPhotos.AsNoTracking()
                .AnyAsync(photo => photo.Id == frame.Id && photo.RemovedAt == null, cancellationToken);
            if (!inUse || Directory.Exists(folder))
            {
                return (Outcome.Skipped, null);
            }

            PhotoFolder.MoveIntoPlace(making, folder, frame.Id, logger);
            return (Outcome.GivenBack, null);
        }
        finally
        {
            if (Directory.Exists(making))
            {
                Directory.Delete(making, recursive: true);
            }
        }
    }

    /// <summary>
    /// The photo's files from its tar, each checked before any is written: the folder named by the photo's
    /// id and, in it, only files, named as the API names them, the original once, as many as the manifest
    /// counted.
    /// </summary>
    private static (List<PhotoFile> Files, string? Problem) ReadTar(Frame frame, byte[] tar)
    {
        var folder = frame.Id.ToString("D") + "/";
        var files = new List<PhotoFile>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            using var reader = new TarReader(new MemoryStream(tar, writable: false));
            while (reader.GetNextEntry() is { } entry)
            {
                if (entry.EntryType == TarEntryType.Directory && entry.Name == folder)
                {
                    continue;
                }

                if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
                {
                    return ([], $"its tar holds {entry.Name}, a {entry.EntryType}, where only the photo's files belong");
                }

                var name = entry.Name.StartsWith(folder, StringComparison.Ordinal) ? entry.Name[folder.Length..] : string.Empty;
                if (!FileName().IsMatch(name))
                {
                    return ([], $"its tar holds {entry.Name}, which is not a file the API makes in the photo's folder");
                }

                if (!names.Add(name))
                {
                    return ([], $"its tar holds {entry.Name} twice");
                }

                // A header may claim more than its tar holds: refused before anything is taken into memory.
                if (entry.Length > tar.Length)
                {
                    return ([], $"its tar says {entry.Name} is {entry.Length} bytes, more than the whole tar");
                }

                var data = new byte[entry.Length];
                entry.DataStream?.ReadExactly(data);
                files.Add(new PhotoFile(name, data, entry.ModificationTime));
            }
        }
        // A header that claims more than the tar holds makes the reader itself refuse to seek past it
        // (found by the review's case: ArgumentOutOfRangeException), before the check above.
        catch (Exception exception) when (exception is InvalidDataException or FormatException or EndOfStreamException
            or ArgumentOutOfRangeException or OverflowException)
        {
            return ([], $"its tar cannot be read: {exception.Message}");
        }

        if (files.Count(file => file.Name.StartsWith("original.", StringComparison.Ordinal)) != 1)
        {
            return ([], "its tar does not hold the photo's original once");
        }

        return files.Count == frame.Files
            ? (files, null)
            : ([], $"its tar holds {files.Count} files where its manifest counted {frame.Files}");
    }

    /// <summary>
    /// One line of the stream, in ASCII, without its newline; null at its end, or when the line is longer
    /// than any of the stream's lines can be.
    /// </summary>
    private static async Task<string?> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        var line = new StringBuilder();
        var one = new byte[1];
        while (await stream.ReadAsync(one, cancellationToken) == 1)
        {
            if (one[0] == (byte)'\n')
            {
                return line.ToString();
            }

            if (one[0] is < 0x20 or > 0x7E || line.Length == MaxLineBytes)
            {
                return null;
            }

            line.Append((char)one[0]);
        }

        return null;
    }

    private static string DirectoryOf(IServiceProvider services) =>
        PhotoFiles.DirectoryOf(
            services.GetRequiredService<IOptions<PhotoOptions>>().Value,
            services.GetRequiredService<IHostEnvironment>());

    /// <summary>The original as it was sent, and each copy by its width (ADR 0067 points 12 to 14).</summary>
    [GeneratedRegex(@"\A(original\.(jpg|png|webp)|[1-9][0-9]{0,4}\.(avif|jpg))\z", RegexOptions.CultureInvariant)]
    private static partial Regex FileName();

    [GeneratedRegex(
        @"\Aphoto ([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}) ([1-9][0-9]{0,3}) ([1-9][0-9]{0,9}) ([0-9a-f]{64})\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex FrameLine();

    /// <summary>A photo's line: its id, its files and its tar's length and SHA-256, from its manifest.</summary>
    private sealed record Frame(Guid Id, int Files, int Bytes, string Sha256)
    {
        public static Frame? Parse(string line)
        {
            var match = FrameLine().Match(line);
            if (!match.Success
                || !long.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var bytes)
                || bytes > MaxPhotoBytes)
            {
                return null;
            }

            return new Frame(
                Guid.ParseExact(match.Groups[1].Value, "D"),
                int.Parse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture),
                (int)bytes,
                match.Groups[4].Value);
        }
    }

    private sealed record PhotoFile(string Name, byte[] Data, DateTimeOffset Modified);
}

/// <summary>What <see cref="PhotoRestore.RunAsync"/> did.</summary>
/// <param name="GivenBack">The photos put back in place.</param>
/// <param name="Refused">The photos whose tar was not the one its manifest describes, or not a photo's.</param>
/// <param name="Skipped">The photos the database no longer needed: in place already, or taken off.</param>
/// <param name="Stopped">Why the stream ended before its last line; null when it came whole.</param>
/// <param name="StillMissing">After the run, the photos the database uses whose folder is still missing.</param>
public sealed record PhotoRestoreReport(
    IReadOnlyList<Guid> GivenBack,
    IReadOnlyList<RefusedPhoto> Refused,
    IReadOnlyList<Guid> Skipped,
    string? Stopped,
    IReadOnlyList<Guid> StillMissing);

/// <summary>A photo not given back, and why.</summary>
public sealed record RefusedPhoto(Guid Id, string Reason);
