using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Infrastructure.Catalog;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// A photo's folder moved into place whole (task 11.4k, ADR 0076): on Windows, which refuses to move a folder
/// with a file open in it, a file held open for a moment is waited out and the wait logged, and one held past
/// about a second is refused as before; any other refusal is thrown at once, everywhere; on Linux, which never
/// refuses so, a file held open does not stop the move. Each test holds the file itself, as some part of Windows
/// does with a new file for under a millisecond, only longer, so the refusal comes every time.
/// </summary>
public sealed class PhotoFolderTests : IDisposable
{
    private const string OnlyWindows = "Only Windows refuses to move a folder with a file open in it (ADR 0076).";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"yalfan-photo-folder-{Guid.NewGuid():N}");
    private readonly CapturingLoggerProvider _logs = new();
    private readonly Guid _id = Guid.NewGuid();

    [Fact]
    public async Task On_windows_a_file_held_open_for_a_moment_is_waited_out_and_the_wait_logged()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), OnlyWindows);
        var (making, folder) = Making();

        // Let go on a thread of its own: the move blocks this one, and a busy thread pool could let go too late.
        var held = File.OpenRead(Path.Combine(making, "original.jpg"));
        var letGo = new Thread(() =>
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(100));
            held.Dispose();
        });
        letGo.Start();
        try
        {
            PhotoFolder.MoveIntoPlace(making, folder, _id, Logger());
        }
        finally
        {
            letGo.Join();
        }

        Assert.Equal("original", await File.ReadAllTextAsync(Path.Combine(folder, "original.jpg"), Cancel));
        Assert.False(Directory.Exists(making));
        Assert.Contains($"Warning: Photo {_id}'s folder was moved into place after ", Assert.Single(_logs.Lines), StringComparison.Ordinal);
    }

    [Fact]
    public void On_windows_a_file_held_open_past_a_second_is_refused_as_before_and_the_folder_left_to_its_caller()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), OnlyWindows);
        var (making, folder) = Making();

        var started = Stopwatch.GetTimestamp();
        using (File.OpenRead(Path.Combine(making, "original.jpg")))
        {
            var refused = Assert.Throws<IOException>(() => PhotoFolder.MoveIntoPlace(making, folder, _id, Logger()));
            Assert.Contains("is denied", refused.Message, StringComparison.Ordinal);
        }

        Assert.InRange(Stopwatch.GetElapsedTime(started), PhotoFolder.Waits.Aggregate(TimeSpan.Zero, (sum, wait) => sum + wait), TimeSpan.FromSeconds(10));
        Assert.True(Directory.Exists(making));
        Assert.False(Directory.Exists(folder));
        Assert.Contains(
            $"Warning: Photo {_id}'s folder was still refused after {PhotoFolder.Waits.Count + 1} tries in ",
            Assert.Single(_logs.Lines),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Any_other_refusal_is_thrown_at_once_and_nothing_waits()
    {
        var (making, folder) = Making();
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "original.jpg"), "in place");

        var started = Stopwatch.GetTimestamp();
        Assert.Throws<IOException>(() => PhotoFolder.MoveIntoPlace(making, folder, _id, Logger()));

        Assert.True(Stopwatch.GetElapsedTime(started) < PhotoFolder.Waits.Aggregate(TimeSpan.Zero, (sum, wait) => sum + wait));
        Assert.Equal("in place", File.ReadAllText(Path.Combine(folder, "original.jpg")));
        Assert.True(Directory.Exists(making));
        Assert.Empty(_logs.Lines);
    }

    [Fact]
    public async Task On_linux_a_file_held_open_does_not_stop_the_move_and_nothing_is_logged()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Linux's own behaviour, which the server and CI have (ADR 0076).");
        var (making, folder) = Making();

        await using (File.OpenRead(Path.Combine(making, "original.jpg")))
        {
            PhotoFolder.MoveIntoPlace(making, folder, _id, Logger());
        }

        Assert.True(File.Exists(Path.Combine(folder, "original.jpg")));
        Assert.False(Directory.Exists(making));
        Assert.Empty(_logs.Lines);
    }

    public void Dispose()
    {
        _logs.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    /// <summary>A photo's folder being made, with its original in it, and the place it moves to.</summary>
    private (string Making, string Folder) Making()
    {
        var folder = Path.Combine(_directory, _id.ToString("D"));
        var making = folder + ".making";
        Directory.CreateDirectory(making);
        File.WriteAllText(Path.Combine(making, "original.jpg"), "original");
        return (making, folder);
    }

    private ILogger Logger() => _logs.CreateLogger(nameof(PhotoFolder));
}
