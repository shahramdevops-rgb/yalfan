using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Yalfan.Application.Common;

namespace Yalfan.Infrastructure.Catalog;

/// <summary>
/// Removes the photos' folders nothing uses (task 11.4m, ADR 0083), and says which photos in use have lost
/// theirs. A server that stops dead while a photo is being made leaves its folder with no row, or half made
/// as <c>&lt;id&gt;.making</c> (ADR 0067): no page names it, and the nightly backup would keep it for good.
/// <list type="bullet">
/// <item>Only a folder older than <see cref="OldEnough"/>, by its own time and not its id's: a photo given
/// back from a backup has an old id and a folder made a moment ago (ADR 0075).</item>
/// <item>A photo taken off is not in use: its folder, had it stayed or come back, goes too.</item>
/// <item>None of the finished photos when the database may not be this folder's: more of them are not in use
/// than are, or more than <see cref="MostLeftBehind"/>. An API started once with an empty database, or with
/// another's, would otherwise delete every photo there is.</item>
/// <item>A photo in use with no folder is only said: its backup gives it back, by a person.</item>
/// </list>
/// </summary>
internal sealed partial class PhotoSweep(
    IAppDbContext db,
    IOptions<PhotoOptions> options,
    IHostEnvironment environment,
    IClock clock,
    ILogger<PhotoSweep> logger)
{
    /// <summary>
    /// A photo takes seconds to make, and its row is saved at once after it: past a day no request can still
    /// be at it, and a person who restores a database has had a day to finish.
    /// </summary>
    public static readonly TimeSpan OldEnough = TimeSpan.FromHours(24);

    /// <summary>
    /// Photos are made one at a time, so a server that stops leaves one or two behind; many more are the
    /// photos of a database that is not here.
    /// </summary>
    public const int MostLeftBehind = 10;

    private const string BeingMade = ".making";

    /// <summary>A log line names this many photos at most; their count is always whole.</summary>
    private const int NamedAtMost = 20;

    public async Task<PhotoSweepReport> RunAsync(CancellationToken cancellationToken)
    {
        var directory = PhotoFiles.DirectoryOf(options.Value, environment);
        var before = clock.UtcNow - OldEnough;

        // The folders first, then the rows: a photo stored in between is a row whose folder is not among these.
        var folders = FoldersIn(directory);
        var inUse = (await db.ProductPhotos.AsNoTracking()
            .Where(photo => photo.RemovedAt == null)
            .Select(photo => photo.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

        var missing = inUse
            .Where(id => !Directory.Exists(PhotoFiles.FolderOf(directory, id)))
            .Order()
            .ToList();
        if (missing.Count > 0)
        {
            LogMissing(logger, missing.Count, Named(missing));
        }

        // One being made is nobody's photo yet, whatever the database: only its age is asked.
        var unfinished = folders
            .Where(folder => folder.Making && folder.Modified < before && Delete(folder))
            .Select(folder => folder.Id)
            .ToList();

        // Those too new to go count too: many photos put in since the backup a database was restored from are
        // one sign, however old each is.
        var finished = folders.Where(folder => !folder.Making).ToList();
        var unused = finished.Where(folder => !inUse.Contains(folder.Id)).ToList();
        var old = unused.Where(folder => folder.Modified < before).ToList();
        var known = finished.Count - unused.Count;

        var removed = new List<Guid>();
        var left = new List<Guid>();
        if (old.Count > 0 && (unused.Count > known || unused.Count > MostLeftBehind))
        {
            left = [.. old.Select(folder => folder.Id).Order()];
            LogLeft(logger, unused.Count, known, Named(left));
        }
        else
        {
            foreach (var folder in old)
            {
                // Asked again just before: a database restored since the rows were read uses it now.
                if (!await db.ProductPhotos.AnyAsync(photo => photo.Id == folder.Id && photo.RemovedAt == null, cancellationToken)
                    && Delete(folder))
                {
                    removed.Add(folder.Id);
                }
            }
        }

        LogSwept(logger, finished.Count, known, removed.Count, unfinished.Count);
        return new PhotoSweepReport(removed, unfinished, left, missing);
    }

    /// <summary>
    /// The photos' folders, each named by an id written as the API writes it; anything else in the directory
    /// is not the API's and is never touched.
    /// </summary>
    private static List<Folder> FoldersIn(string directory)
    {
        var folders = new List<Folder>();
        var photos = new DirectoryInfo(directory);
        if (!photos.Exists)
        {
            return folders;
        }

        foreach (var entry in photos.EnumerateDirectories())
        {
            var making = entry.Name.EndsWith(BeingMade, StringComparison.Ordinal);
            var name = making ? entry.Name[..^BeingMade.Length] : entry.Name;
            if (Guid.TryParseExact(name, "D", out var id) && name == id.ToString("D"))
            {
                folders.Add(new Folder(entry.FullName, id, making, entry.LastWriteTimeUtc));
            }
        }

        return folders;
    }

    /// <summary>One that cannot be deleted is said and left for the next day, and the others still go.</summary>
    private bool Delete(Folder folder)
    {
        try
        {
            Directory.Delete(folder.Path, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
            // Taken off in the panel since the folders were read.
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogNotDeleted(logger, folder.Path, exception);
            return false;
        }

        LogDeleted(logger, folder.Path, folder.Modified);
        return true;
    }

    private static string Named(List<Guid> ids) =>
        string.Join(", ", ids.Take(NamedAtMost)) + (ids.Count > NamedAtMost ? ", ..." : string.Empty);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Photos in use whose folder is missing: {Count}; restore.ps1 -Photos gives them back (docs/server.md): {Photos}")]
    private static partial void LogMissing(ILogger logger, int count, string photos);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Photos' folders that no photo in use has: {Unused}, beside {Known} in use; none removed, since this database may not be the one of these photos (ADR 0083; docs/server.md): {Photos}")]
    private static partial void LogLeft(ILogger logger, int unused, int known, string photos);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "The photos' folder {Folder}, last changed {Modified}, was removed: no photo in use has it (ADR 0083)")]
    private static partial void LogDeleted(ILogger logger, string folder, DateTimeOffset modified);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The photos' folder {Folder}, which no photo in use has, could not be removed")]
    private static partial void LogNotDeleted(ILogger logger, string folder, Exception exception);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "The photos' folders were looked through: {Finished} whole, {Known} of them in use; removed {Removed} of them, and {Unfinished} half made")]
    private static partial void LogSwept(ILogger logger, int finished, int known, int removed, int unfinished);

    private sealed record Folder(string Path, Guid Id, bool Making, DateTimeOffset Modified);
}

/// <summary>
/// What a sweep did: the finished photos removed, the ones removed half made, the old ones left because the
/// database may not be theirs, and the photos in use whose folder is missing.
/// </summary>
internal sealed record PhotoSweepReport(
    IReadOnlyList<Guid> Removed,
    IReadOnlyList<Guid> Unfinished,
    IReadOnlyList<Guid> Left,
    IReadOnlyList<Guid> Missing);
