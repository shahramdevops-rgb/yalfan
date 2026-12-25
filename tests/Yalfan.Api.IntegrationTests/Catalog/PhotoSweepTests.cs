using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Store;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Catalog;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Catalog.PhotoApi;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// The photos' folders with no photo in use (task 11.4m, ADR 0083): removed once a day old, never sooner, and
/// none of them when the database may not be the one of these photos. Each test sweeps a directory of its own,
/// so what it counts there is its own; the rows are the class's one database, whose photos of the other tests
/// are then missing there, so a test looks for its own among them.
/// </summary>
public sealed class PhotoSweepTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private static readonly TimeSpan Old = PhotoSweep.OldEnough + TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Young = PhotoSweep.OldEnough - TimeSpan.FromMinutes(1);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"yalfan-photo-sweep-{Guid.NewGuid():N}");
    private readonly CapturingLoggerProvider _logs = new();

    [Fact]
    public async Task A_folder_with_no_row_is_removed_once_a_day_old_and_a_newer_one_and_a_photo_in_use_stay()
    {
        var used = await PhotosInUseHereAsync(2);
        var left = Folder(Guid.CreateVersion7(), Old);
        var justMade = Folder(Guid.CreateVersion7(), Young);

        var report = await SweepAsync();

        Assert.Equal([left], report.Removed);
        Assert.Empty(report.Left);
        Assert.Equal([.. used.Append(justMade).Order()], Remaining());
        Assert.Contains(_logs.Lines, line => line.Contains("Information: The photos' folder ", StringComparison.Ordinal)
            && line.Contains(left.ToString("D"), StringComparison.Ordinal));
    }

    [Fact]
    public async Task One_left_half_made_is_removed_once_a_day_old_even_beside_no_photo_the_database_knows()
    {
        var left = Folder(Guid.CreateVersion7(), Old, making: true);
        var beingMade = Folder(Guid.CreateVersion7(), Young, making: true);

        var report = await SweepAsync();

        Assert.Equal([left], report.Unfinished);
        Assert.Empty(report.Removed);
        Assert.Equal([$"{beingMade:D}.making"], Directory.GetDirectories(_directory).Select(Path.GetFileName));
    }

    [Fact]
    public async Task A_photo_given_back_a_moment_ago_stays_though_its_id_is_old()
    {
        // As restore-photos makes one (ADR 0075): an id of last year, its folder being made now.
        Folder(await PhotoInUseAsync(), Old);
        var id = Guid.CreateVersion7(factory.Time.GetUtcNow().AddYears(-1));
        Folder(id, TimeSpan.Zero, making: true);
        Folder(id, TimeSpan.Zero);

        var report = await SweepAsync();

        Assert.Empty(report.Unfinished);
        Assert.Empty(report.Removed);
        Assert.Equal(3, Directory.GetDirectories(_directory).Length);
    }

    [Fact]
    public async Task A_photo_taken_off_whose_folder_came_back_is_removed()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        var (bag, kept) = await office.NewBagAsync(model);
        var takenOff = await office.AddPhotoAsync(model, bag);
        Assert.Equal(HttpStatusCode.OK, (await office.DeleteAsync($"/panel/catalog/products/{model}/photos/{takenOff}", Cancel)).StatusCode);
        Folder(kept, Old);
        Folder(takenOff, Old);

        var report = await SweepAsync();

        Assert.Equal([takenOff], report.Removed);
        Assert.Equal([kept], Remaining());
        Assert.DoesNotContain(takenOff, report.Missing);
    }

    [Fact]
    public async Task None_is_removed_when_the_database_knows_no_photo_here()
    {
        var photos = Enumerable.Range(0, 3).Select(_ => Folder(Guid.CreateVersion7(), Old)).ToList();

        var report = await SweepAsync();

        Assert.Empty(report.Removed);
        Assert.Equal(photos.Order(), report.Left);
        Assert.Equal(photos.Order(), Remaining().Order());
        Assert.Contains(_logs.Lines, line => line.Contains(
            "Warning: Photos' folders that no photo in use has: 3, beside 0 in use; none removed", StringComparison.Ordinal));
    }

    /// <summary>
    /// The two brakes, each at its edge: with few photos in use (a lost database, one photo put in since), more
    /// not in use than in use; with many, more than a stopped server leaves. One of those not in use is new, which
    /// counts too and stays either way.
    /// </summary>
    [Theory]
    [InlineData(2, 2, true)]
    [InlineData(2, 3, false)]
    [InlineData(12, PhotoSweep.MostLeftBehind, true)]
    [InlineData(12, PhotoSweep.MostLeftBehind + 1, false)]
    public async Task None_is_removed_when_too_many_are_not_in_use(int inUse, int notInUse, bool goes)
    {
        await PhotosInUseHereAsync(inUse);
        var old = Enumerable.Range(0, notInUse - 1).Select(_ => Folder(Guid.CreateVersion7(), Old)).ToList();
        Folder(Guid.CreateVersion7(), Young);

        var report = await SweepAsync();

        Assert.Equal(goes ? old.Order() : [], report.Removed.Order());
        Assert.Equal(goes ? [] : old.Order(), report.Left);
        Assert.Equal(inUse + 1 + (goes ? 0 : old.Count), Remaining().Count);
    }

    [Fact]
    public async Task A_photo_of_the_stores_first_page_is_in_use_until_another_takes_its_place()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var used = await PhotosInUseHereAsync(2);
        var before = Folder(await office.NewPagePhotoAsync("top"), Old);
        var top = Folder(await office.NewPagePhotoAsync("top"), Old);
        var lost = await office.NewPagePhotoAsync("sewing");

        var report = await SweepAsync();

        // Its row taken off as the other came, `before` goes; the page's own stays, and its lost one is said.
        Assert.Equal([before], report.Removed);
        Assert.Equal([.. used.Append(top).Order()], Remaining());
        Assert.Contains(lost, report.Missing);
        Assert.DoesNotContain(top, report.Missing);
    }

    [Fact]
    public async Task One_whose_row_comes_back_before_it_is_deleted_stays()
    {
        Folder(await PhotoInUseAsync(), Old);
        var back = Folder(await PhotoInUseAsync(), Old);
        await SetRemovedAsync(back, factory.Time.GetUtcNow());

        // The same API on the same database, its commands watched: the rows' list is the first, and the row is
        // in use again before the second, as after a database restored meanwhile.
        var moment = new CommandMoment();
        await using var watched = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<AppDbContext>((_, options) => options.AddInterceptors(moment))));
        await using var scope = watched.Services.CreateAsyncScope();
        moment.Before(2, () => SetRemovedAsync(back, null));

        var report = await SweepAsync(scope.ServiceProvider);

        Assert.Contains("product_photos", moment.Command, StringComparison.Ordinal);
        Assert.Empty(report.Removed);
        Assert.Contains(back, Remaining());
    }

    [Fact]
    public async Task What_is_not_a_photos_folder_is_never_touched()
    {
        Folder(await PhotoInUseAsync(), Old);
        var id = Guid.NewGuid();
        string[] others = ["lost+found", "backup.making", ".making", id.ToString("N"), $"{id:D}.old", $"{{{id:D}}}"];
        foreach (var other in others)
        {
            Make(other, Old);
        }

        var file = Path.Combine(_directory, Guid.NewGuid().ToString("D"));
        await File.WriteAllTextAsync(file, "a file, no folder", Cancel);
        File.SetLastWriteTimeUtc(file, Ago(Old));

        var report = await SweepAsync();

        Assert.Empty(report.Removed);
        Assert.Empty(report.Unfinished);
        Assert.All(others, other => Assert.True(Directory.Exists(Path.Combine(_directory, other))));
        Assert.True(File.Exists(file));
    }

    [Fact]
    public async Task A_photo_in_use_with_no_folder_is_said()
    {
        var here = Folder(await PhotoInUseAsync(), Old);
        var lost = await PhotoInUseAsync();

        var report = await SweepAsync();

        Assert.Contains(lost, report.Missing);
        Assert.DoesNotContain(here, report.Missing);
        Assert.Contains(_logs.Lines, line => line.Contains(
            $"Warning: Photos in use whose folder is missing: {report.Missing.Count}; restore.ps1 -Photos", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_directory_that_is_not_there_yet_is_an_empty_one()
    {
        var report = await SweepAsync();

        Assert.Empty(report.Removed);
        Assert.Empty(report.Left);
        Assert.False(Directory.Exists(_directory));
    }

    [Fact]
    public async Task One_that_cannot_be_removed_is_said_and_the_others_still_go()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to delete a file held open.");
        await PhotosInUseHereAsync(2);
        var held = Folder(Guid.CreateVersion7(), Old);
        var other = Folder(Guid.CreateVersion7(), Old);

        PhotoSweepReport report;
        await using (File.OpenRead(Path.Combine(_directory, held.ToString("D"), "original.jpg")))
        {
            report = await SweepAsync();
        }

        Assert.Equal([other], report.Removed);
        Assert.Contains(_logs.Lines, line => line.Contains("could not be removed", StringComparison.Ordinal)
            && line.Contains(held.ToString("D"), StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_worker_sweeps_the_apis_own_photos_as_the_api_starts()
    {
        // The API's own directory and services: a photo put in by the panel beside one a stopped server left.
        var used = await PhotoInUseAsync();
        var left = Guid.CreateVersion7();
        Make(factory.PhotosDirectory, left.ToString("D"), Old);
        Directory.SetLastWriteTimeUtc(Path.Combine(factory.PhotosDirectory, used.ToString("D")), Ago(Old));

        using var worker = new PhotoSweeper(factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<PhotoSweeper>.Instance);
        await worker.StartAsync(Cancel);
        try
        {
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
            wait.CancelAfter(TimeSpan.FromSeconds(10));
            while (Directory.Exists(Path.Combine(factory.PhotosDirectory, left.ToString("D"))))
            {
                await Task.Delay(20, wait.Token);
            }
        }
        finally
        {
            await worker.StopAsync(Cancel);
        }

        Assert.True(Directory.Exists(Path.Combine(factory.PhotosDirectory, used.ToString("D"))));
    }

    public void Dispose()
    {
        _logs.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private async Task<PhotoSweepReport> SweepAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await SweepAsync(scope.ServiceProvider);
    }

    private async Task<PhotoSweepReport> SweepAsync(IServiceProvider services)
    {
        using var loggers = LoggerFactory.Create(logging => logging.AddProvider(_logs));
        var sweep = new PhotoSweep(
            services.GetRequiredService<IAppDbContext>(),
            Options.Create(new PhotoOptions { Directory = _directory }),
            services.GetRequiredService<IHostEnvironment>(),
            services.GetRequiredService<IClock>(),
            loggers.CreateLogger<PhotoSweep>());
        return await sweep.RunAsync(Cancel);
    }

    /// <summary>A photo put in by the panel: its row in use, its own folder in the API's directory.</summary>
    private async Task<Guid> PhotoInUseAsync()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        return (await office.NewBagAsync(model)).Photo;
    }

    /// <summary>This many photos in use, twelve at most, each with an old folder in the test's directory.</summary>
    private async Task<List<Guid>> PhotosInUseHereAsync(int count)
    {
        // The first by the panel, with its bag; the others as rows of the same bag, whose files no test reads.
        var ids = new List<Guid> { await PhotoInUseAsync() };
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var photos = await db.ProductPhotos.Where(photo => photo.Id == ids[0]).ToListAsync(Cancel);
        var bag = await db.ProductPatterns.SingleAsync(pattern => pattern.Id == photos[0].PatternId, Cancel);
        while (photos.Count < count)
        {
            var added = ProductPhoto.Add(Guid.CreateVersion7(), bag, photos, 400, 500, [], factory.Time.GetUtcNow()).Value;
            db.ProductPhotos.Add(added);
            photos.Add(added);
            ids.Add(added.Id);
        }

        await db.SaveChangesAsync(Cancel);
        return [.. ids.Select(id => Folder(id, Old))];
    }

    /// <summary>The photo's row said to be taken off, or in use again, its files left alone.</summary>
    private async Task SetRemovedAsync(Guid id, DateTimeOffset? at)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var photo = await db.ProductPhotos.SingleAsync(each => each.Id == id, Cancel);
        db.Entry(photo).Property(each => each.RemovedAt).CurrentValue = at;
        await db.SaveChangesAsync(Cancel);
    }

    /// <summary>A photo's folder in the test's directory, last changed this long ago.</summary>
    private Guid Folder(Guid id, TimeSpan age, bool making = false)
    {
        Make(id.ToString("D") + (making ? ".making" : string.Empty), age);
        return id;
    }

    private void Make(string name, TimeSpan age) => Make(_directory, name, age);

    private void Make(string directory, string name, TimeSpan age)
    {
        var folder = Path.Combine(directory, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "original.jpg"), "original");
        Directory.SetLastWriteTimeUtc(folder, Ago(age));
    }

    private DateTime Ago(TimeSpan age) => (factory.Time.GetUtcNow() - age).UtcDateTime;

    /// <summary>The finished photos still in the test's directory, by id.</summary>
    private List<Guid> Remaining() =>
        [.. Directory.GetDirectories(_directory).Select(folder => Guid.ParseExact(Path.GetFileName(folder), "D")).Order()];
}
