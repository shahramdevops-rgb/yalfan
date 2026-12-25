using System.Formats.Tar;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Store;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Catalog;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Catalog.PhotoApi;

namespace Yalfan.Api.IntegrationTests.Deployment;

/// <summary>
/// The API's <c>restore-photos</c> command (task 11.4l, ADR 0075): the photos the database uses whose
/// folder is missing, given back from the tars restore.ps1 streams to it, each as GNU tar wrote it in
/// the nightly backup (ADR 0074). Run here the way the command runs it, with the API's own services.
/// The tests of a class share one database and one photos' folder, so each looks at its own photos.
/// </summary>
public sealed class PhotoRestoreTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _visitor = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task A_lost_photo_comes_back_as_it_was_and_shows_again_and_the_others_are_left_alone()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (_, lost) = await NewPhotoAsync(office);
        var (_, kept) = await NewPhotoAsync(office);
        var backup = Backup(lost);
        var before = Snapshot(lost);
        var keptBefore = Snapshot(kept);
        Directory.Delete(FolderOf(lost), recursive: true);

        var missing = await PhotoRestore.MissingAsync(factory.Services, Cancel);
        Assert.Contains(lost, missing);
        Assert.DoesNotContain(kept, missing);

        var report = await RestoreAsync(backup.Frame());

        Assert.Null(report.Stopped);
        Assert.Equal([lost], report.GivenBack);
        Assert.Empty(report.Refused);
        Assert.DoesNotContain(lost, report.StillMissing);
        Assert.Equal(before, Snapshot(lost));
        Assert.Equal(keptBefore, Snapshot(kept));
        Assert.False(Directory.Exists(FolderOf(lost) + ".making"));
        var copy = await _visitor.GetAsync($"/photos/{lost}/360.jpg", Cancel);
        Assert.Equal(HttpStatusCode.OK, copy.StatusCode);
        Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(FolderOf(lost), "360.jpg"), Cancel), await copy.Content.ReadAsByteArrayAsync(Cancel));
    }

    [Fact]
    public async Task A_photo_of_the_stores_first_page_comes_back_and_one_another_replaced_never()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var replaced = await office.NewPagePhotoAsync("top");
        var replacedBackup = Backup(replaced);
        var lost = await office.NewPagePhotoAsync("top");
        var backup = Backup(lost);
        var before = Snapshot(lost);
        Directory.Delete(FolderOf(lost), recursive: true);

        var missing = await PhotoRestore.MissingAsync(factory.Services, Cancel);
        Assert.Contains(lost, missing);
        Assert.DoesNotContain(replaced, missing);
        var report = await RestoreAsync(replacedBackup.Frame(), backup.Frame());

        Assert.Equal([lost], report.GivenBack);
        Assert.Equal([replaced], report.Skipped);
        Assert.Equal(before, Snapshot(lost));
        Assert.False(Directory.Exists(FolderOf(replaced)));
    }

    [Fact]
    public async Task A_photo_taken_off_never_comes_back_though_its_backup_is_sent()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, photo) = await NewPhotoAsync(office);
        var backup = Backup(photo);
        Assert.Equal(HttpStatusCode.OK, (await office.DeleteAsync($"/panel/catalog/products/{model}/photos/{photo}", Cancel)).StatusCode);
        Assert.False(Directory.Exists(FolderOf(photo)));

        Assert.DoesNotContain(photo, await PhotoRestore.MissingAsync(factory.Services, Cancel));
        var report = await RestoreAsync(backup.Frame());

        Assert.Equal([photo], report.Skipped);
        Assert.Empty(report.GivenBack);
        Assert.False(Directory.Exists(FolderOf(photo)));
        Assert.False(Directory.Exists(FolderOf(photo) + ".making"));
    }

    [Fact]
    public async Task A_photo_in_place_is_never_written_over()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (_, photo) = await NewPhotoAsync(office);
        var backup = Backup(photo);
        var changed = Path.Combine(FolderOf(photo), "360.jpg");
        await File.WriteAllTextAsync(changed, "changed in place", Cancel);

        var report = await RestoreAsync(backup.Frame());

        Assert.Equal([photo], report.Skipped);
        Assert.Equal("changed in place", await File.ReadAllTextAsync(changed, Cancel));
    }

    [Theory]
    [InlineData("its SHA-256 is not its manifest's", "SHA-256 is")]
    [InlineData("a file the API does not make", "not a file the API makes")]
    [InlineData("a file outside its folder", "not a file the API makes")]
    [InlineData("a file in another photo's folder", "not a file the API makes")]
    [InlineData("a link", "SymbolicLink")]
    [InlineData("a folder inside it", "Directory")]
    [InlineData("a file twice", "twice")]
    [InlineData("more files than its manifest counted", "where its manifest counted")]
    [InlineData("no original", "original once")]
    [InlineData("no tar at all", "cannot be read")]
    [InlineData("a file longer than the whole tar", "its tar")]
    public async Task A_tar_that_is_not_its_manifests_or_not_a_photos_is_refused_with_nothing_written_and_the_next_comes_back(
        string what, string reason)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (_, bad) = await NewPhotoAsync(office);
        var (_, good) = await NewPhotoAsync(office);
        var badBackup = Backup(bad);
        var goodBackup = Backup(good);
        Directory.Delete(FolderOf(bad), recursive: true);
        Directory.Delete(FolderOf(good), recursive: true);
        var files = badBackup.Files;
        var other = Guid.CreateVersion7();
        var frame = what switch
        {
            "its SHA-256 is not its manifest's" => Frame(bad, files.Count, badBackup.Tar, sha256: Sha256("another tar"u8.ToArray())),
            "a file the API does not make" => Frame(bad, files.Count + 1, Tar(bad, files, extra: (TarEntryType.RegularFile, $"{bad}/run.sh"))),
            "a file outside its folder" => Frame(bad, files.Count + 1, Tar(bad, files, extra: (TarEntryType.RegularFile, $"{bad}/../360.jpg"))),
            "a file in another photo's folder" => Frame(bad, files.Count + 1, Tar(bad, files, extra: (TarEntryType.RegularFile, $"{other}/360.jpg"))),
            "a link" => Frame(bad, files.Count + 1, Tar(bad, files, extra: (TarEntryType.SymbolicLink, $"{bad}/720.jpg"))),
            "a folder inside it" => Frame(bad, files.Count + 1, Tar(bad, files, extra: (TarEntryType.Directory, $"{bad}/360/"))),
            "a file twice" => Frame(bad, files.Count + 1, Tar(bad, [.. files, files[^1]])),
            "more files than its manifest counted" => Frame(bad, files.Count + 1, badBackup.Tar),
            "no original" => Frame(bad, files.Count - 1, Tar(bad, [.. files.Where(file => !file.Name.StartsWith("original.", StringComparison.Ordinal))])),
            "a file longer than the whole tar" => Frame(bad, files.Count, ClaimingFourGigabytes(badBackup.Tar)),
            _ => Frame(bad, files.Count, Encoding.ASCII.GetBytes(new string('x', 1024))),
        };

        var report = await RestoreAsync(frame, goodBackup.Frame());

        var refused = Assert.Single(report.Refused);
        Assert.Equal(bad, refused.Id);
        Assert.Contains(reason, refused.Reason, StringComparison.Ordinal);
        Assert.False(Directory.Exists(FolderOf(bad)));
        Assert.False(Directory.Exists(FolderOf(bad) + ".making"));
        Assert.False(Directory.Exists(FolderOf(other)));
        Assert.False(File.Exists(Path.Combine(factory.PhotosDirectory, "360.jpg")));
        Assert.Contains(bad, report.StillMissing);
        Assert.Equal([good], report.GivenBack);
        Assert.Null(report.Stopped);
    }

    [Fact]
    public async Task A_stream_cut_off_keeps_the_photos_given_back_before_it()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (_, first) = await NewPhotoAsync(office);
        var (_, second) = await NewPhotoAsync(office);
        var firstBackup = Backup(first);
        var secondFrame = Backup(second).Frame();
        Directory.Delete(FolderOf(first), recursive: true);
        Directory.Delete(FolderOf(second), recursive: true);

        var report = await RestoreAsync(end: false, firstBackup.Frame(), secondFrame[..(secondFrame.Length / 2)]);

        Assert.Equal($"the stream stopped inside the photo {second}", report.Stopped);
        Assert.Equal([first], report.GivenBack);
        Assert.True(Directory.Exists(FolderOf(first)));
        Assert.False(Directory.Exists(FolderOf(second)));
        Assert.False(Directory.Exists(FolderOf(second) + ".making"));
        Assert.Contains(second, report.StillMissing);
    }

    [Fact]
    public async Task A_stream_without_its_end_line_keeps_its_photos_and_is_said_to_be_cut_off()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (_, photo) = await NewPhotoAsync(office);
        var backup = Backup(photo);
        Directory.Delete(FolderOf(photo), recursive: true);

        var report = await RestoreAsync(end: false, backup.Frame());

        Assert.Equal("the stream stopped before its last line", report.Stopped);
        Assert.Equal([photo], report.GivenBack);
        Assert.DoesNotContain(photo, report.StillMissing);
    }

    [Theory]
    [InlineData("a byte order mark before it")]
    [InlineData("another version")]
    [InlineData("a photo longer than any photo")]
    [InlineData("a line that is no photo's")]
    public async Task A_stream_that_is_not_one_stops_and_gives_nothing_back(string what)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (_, photo) = await NewPhotoAsync(office);
        var backup = Backup(photo);
        Directory.Delete(FolderOf(photo), recursive: true);
        var tar = backup.Tar;
        var body = what switch
        {
            "a byte order mark before it" => [.. "\uFEFF"u8, .. Header, .. backup.Frame(), .. End],
            "another version" => [.. "yalfan-photos 2\n"u8, .. backup.Frame(), .. End],
            "a photo longer than any photo" => [.. Header, .. Encoding.ASCII.GetBytes($"photo {photo} 5 {PhotoRestore.MaxPhotoBytes + 1} {Sha256(tar)}\n"), .. tar, .. End],
            _ => (byte[])[.. Header, .. Encoding.ASCII.GetBytes($"photo {photo} 5 {tar.Length}\n"), .. tar, .. End],
        };

        var report = await PhotoRestore.RunAsync(factory.Services, new MemoryStream(body), Cancel);

        Assert.NotNull(report.Stopped);
        Assert.Empty(report.GivenBack);
        Assert.False(Directory.Exists(FolderOf(photo)));
        Assert.Contains(photo, report.StillMissing);
    }

    [Fact]
    public async Task A_folder_left_half_made_by_a_restore_that_stopped_is_made_again()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (_, photo) = await NewPhotoAsync(office);
        var backup = Backup(photo);
        var before = Snapshot(photo);
        Directory.Delete(FolderOf(photo), recursive: true);
        Directory.CreateDirectory(FolderOf(photo) + ".making");
        await File.WriteAllTextAsync(Path.Combine(FolderOf(photo) + ".making", "original.jpg"), "half", Cancel);

        var report = await RestoreAsync(backup.Frame());

        Assert.Equal([photo], report.GivenBack);
        Assert.Equal(before, Snapshot(photo));
        Assert.False(Directory.Exists(FolderOf(photo) + ".making"));
    }

    private static byte[] Header => "yalfan-photos 1\n"u8.ToArray();

    private static byte[] End => "end\n"u8.ToArray();

    private Task<PhotoRestoreReport> RestoreAsync(params byte[][] frames) => RestoreAsync(end: true, frames);

    private Task<PhotoRestoreReport> RestoreAsync(bool end, params byte[][] frames)
    {
        byte[] body = [.. Header, .. frames.SelectMany(frame => frame), .. end ? End : []];
        return PhotoRestore.RunAsync(factory.Services, new MemoryStream(body), Cancel);
    }

    private static async Task<(Guid Model, Guid Photo)> NewPhotoAsync(HttpClient office)
    {
        var (model, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        var (_, photo) = await office.NewBagAsync(model);
        return (model, photo);
    }

    private string FolderOf(Guid photo) => Path.Combine(factory.PhotosDirectory, photo.ToString("D"));

    /// <summary>Each file's name, bytes and time, in order; the time to the second, as a tar keeps it.</summary>
    private List<(string Name, string Sha256, DateTime Modified)> Snapshot(Guid photo) =>
        [.. Directory.GetFiles(FolderOf(photo))
            .Order(StringComparer.Ordinal)
            .Select(path => (Path.GetFileName(path), Sha256(File.ReadAllBytes(path)), ToTheSecond(File.GetLastWriteTimeUtc(path))))];

    private static DateTime ToTheSecond(DateTime time) => new(time.Ticks - (time.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);

    /// <summary>The photo's folder as the nightly backup tars it (ADR 0074): GNU tar, by name, the folder first.</summary>
    private PhotoBackup Backup(Guid photo)
    {
        var files = Directory.GetFiles(FolderOf(photo))
            .Order(StringComparer.Ordinal)
            .Select(path => new PhotoBackupFile(Path.GetFileName(path), File.ReadAllBytes(path), File.GetLastWriteTimeUtc(path)))
            .ToList();
        return new PhotoBackup(photo, files, Tar(photo, files));
    }

    private static byte[] Tar(Guid photo, IReadOnlyList<PhotoBackupFile> files, (TarEntryType Type, string Name)? extra = null)
    {
        using var tar = new MemoryStream();
        using (var writer = new TarWriter(tar, TarEntryFormat.Gnu, leaveOpen: true))
        {
            writer.WriteEntry(new GnuTarEntry(TarEntryType.Directory, $"{photo}/"));
            foreach (var file in files)
            {
                writer.WriteEntry(new GnuTarEntry(TarEntryType.RegularFile, $"{photo}/{file.Name}")
                {
                    DataStream = new MemoryStream(file.Data),
                    ModificationTime = file.Modified,
                });
            }

            if (extra is { } entry)
            {
                writer.WriteEntry(entry.Type switch
                {
                    TarEntryType.SymbolicLink => new GnuTarEntry(entry.Type, entry.Name) { LinkName = "/etc/passwd" },
                    TarEntryType.Directory => new GnuTarEntry(entry.Type, entry.Name),
                    _ => new GnuTarEntry(entry.Type, entry.Name) { DataStream = new MemoryStream("#!/bin/sh\n"u8.ToArray()) },
                });
            }
        }

        return tar.ToArray();
    }

    /// <summary>
    /// The tar with its first file's header saying 4 GB, its checksum made again, as a tar of someone's own
    /// making could: the folder's header is the first 512 bytes, the file's the next.
    /// </summary>
    private static byte[] ClaimingFourGigabytes(byte[] tar)
    {
        var changed = tar.ToArray();
        var header = changed.AsSpan(512, 512);
        Encoding.ASCII.GetBytes("37777777777\0").CopyTo(header[124..136]);
        header[148..156].Fill((byte)' ');
        var sum = 0;
        foreach (var value in header)
        {
            sum += value;
        }

        Encoding.ASCII.GetBytes(Convert.ToString(sum, 8).PadLeft(6, '0') + "\0 ").CopyTo(header[148..156]);
        return changed;
    }

    private static byte[] Frame(Guid photo, int files, byte[] tar, string? sha256 = null) =>
        [.. Encoding.ASCII.GetBytes($"photo {photo} {files} {tar.Length} {sha256 ?? Sha256(tar)}\n"), .. tar];

    private static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private sealed record PhotoBackupFile(string Name, byte[] Data, DateTime Modified);

    private sealed record PhotoBackup(Guid Photo, List<PhotoBackupFile> Files, byte[] Tar)
    {
        public byte[] Frame() => PhotoRestoreTests.Frame(Photo, Files.Count, Tar);
    }
}
