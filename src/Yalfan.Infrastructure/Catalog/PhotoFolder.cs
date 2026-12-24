using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Yalfan.Infrastructure.Catalog;

/// <summary>
/// A photo's folder, made beside its place as <c>&lt;id&gt;.making</c>, moved there whole (ADR 0067 point 11):
/// by the API as a photo comes, and by the restore of the photos (ADR 0075 point 8).
/// <para>
/// Windows refuses to move a folder while any file in it is open, whichever program holds it, and on the
/// developer's machine some part of Windows now and then opens a new file on drive C for under a millisecond
/// (ADR 0076). There a move refused so is tried again after a short wait, for about a
/// second, and each move that had to wait is logged; past that second the refusal is thrown, as before. Linux
/// never refuses to move a folder for an open file, so there a refusal is thrown at once.
/// </para>
/// </summary>
internal static partial class PhotoFolder
{
    /// <summary>
    /// The waits between tries, about a second in all: every hold measured lasted under a millisecond, so the
    /// first wait is enough, and a photo sent waits no longer than this for a folder that will not move.
    /// </summary>
    internal static readonly IReadOnlyList<TimeSpan> Waits =
        [.. new[] { 1, 2, 5, 10, 20, 50, 100, 200, 300, 300 }.Select(milliseconds => TimeSpan.FromMilliseconds(milliseconds))];

    /// <summary>Windows' ERROR_ACCESS_DENIED as .NET gives it, the refusal of a folder with a file open in it.</summary>
    private const int AccessDenied = unchecked((int)0x80070005);

    /// <summary>Moves <paramref name="making"/> to <paramref name="folder"/>, throwing as <see cref="Directory.Move"/> does.</summary>
    public static void MoveIntoPlace(string making, string folder, Guid id, ILogger logger)
    {
        var started = Stopwatch.GetTimestamp();
        for (var refusals = 0; ; refusals++)
        {
            try
            {
                Directory.Move(making, folder);
            }
            catch (IOException exception) when (HeldOpen(exception))
            {
                if (refusals == Waits.Count)
                {
                    LogGaveUp(logger, id, refusals + 1, Milliseconds(started));
                    throw;
                }

                Thread.Sleep(Waits[refusals]);
                continue;
            }

            if (refusals > 0)
            {
                LogWaited(logger, id, refusals, Milliseconds(started));
            }

            return;
        }
    }

    private static bool HeldOpen(IOException exception) => OperatingSystem.IsWindows() && exception.HResult == AccessDenied;

    private static long Milliseconds(long started) => (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Photo {PhotoId}'s folder was moved into place after {Refusals} refusals in {Milliseconds} ms: another program had a file in it open (ADR 0076)")]
    private static partial void LogWaited(ILogger logger, Guid photoId, int refusals, long milliseconds);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Photo {PhotoId}'s folder was still refused after {Tries} tries in {Milliseconds} ms (ADR 0076)")]
    private static partial void LogGaveUp(ILogger logger, Guid photoId, int tries, long milliseconds);
}
