using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Store.StorePageApi;

namespace Yalfan.Api.IntegrationTests.Store;

/// <summary>
/// The workshop's own photos on the store's first page (task 11.4h, ADR 0087): put in a place by the office,
/// one in each, shown by the store, and gone from their address once taken off or replaced. The tests of a
/// class share one database and so one top and three steps: each puts there what it reads.
/// </summary>
public sealed class StorePageTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Products = "/panel/catalog/products";

    private readonly HttpClient _visitor = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Theory]
    [InlineData("top")]
    [InlineData("cutting")]
    [InlineData("sewing")]
    [InlineData("checking")]
    public async Task A_photo_put_in_a_place_is_the_stores_and_taken_off_is_gone(string place)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);

        var photo = await office.NewPagePhotoAsync(place);

        foreach (var locale in new[] { "fa", "ar", "en" })
        {
            var shown = (await CatalogAsync(locale)).GetProperty("page").GetProperty(place);
            Assert.Equal(photo, shown.GetProperty("id").GetGuid());
            Assert.Equal((400, 500), (shown.GetProperty("width").GetInt32(), shown.GetProperty("height").GetInt32()));
            Assert.Equal([360, 400], shown.GetProperty("widths").EnumerateArray().Select(width => width.GetInt32()));
        }

        Assert.Equal(HttpStatusCode.OK, (await _visitor.GetAsync($"/photos/{photo}/360.avif", Cancel)).StatusCode);

        var removed = await office.DeleteAsync($"{Page}/photos/{photo}", Cancel);

        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Null(PhotoAt(await removed.Body(), place));
        Assert.Equal(JsonValueKind.Null, (await CatalogAsync("fa")).GetProperty("page").GetProperty(place).ValueKind);
        AssertGone(photo);
        Assert.Equal(HttpStatusCode.NotFound, (await _visitor.GetAsync($"/photos/{photo}/360.avif", Cancel)).StatusCode);
        Assert.Equal("catalog.photo_not_found", await (await office.DeleteAsync($"{Page}/photos/{photo}", Cancel)).ErrorCode());
    }

    [Fact]
    public async Task A_photo_put_where_one_is_takes_its_place_and_the_old_one_is_deleted()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var before = await office.NewPagePhotoAsync("top");
        var step = await office.NewPagePhotoAsync("sewing");

        var after = await office.NewPagePhotoAsync("top");

        var page = await PageAsync(office);
        Assert.Equal((after, step), (PhotoAt(page, "top"), PhotoAt(page, "sewing")));
        AssertGone(before);
        Assert.True(Directory.Exists(FolderOf(after)));
        Assert.True(Directory.Exists(FolderOf(step)));

        // Refused: the one there stays, with its files.
        var refused = await office.PutPagePhotoAsync("top", "a letter, not a picture"u8.ToArray(), replaces: after);
        Assert.Equal("catalog.photo_unreadable", await refused.ErrorCode());
        var heavy = await office.PutPagePhotoAsync("top", new byte[(25 * 1024 * 1024) + 1], replaces: after);
        Assert.Equal("catalog.photo_too_large", await heavy.ErrorCode());
        Assert.Equal(after, PhotoAt(await PageAsync(office), "top"));
        Assert.True(Directory.Exists(FolderOf(after)));
    }

    [Fact]
    public async Task A_photo_put_in_from_a_page_read_before_anothers_is_refused_and_the_others_stays()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var group = await office.CreateCategoryAsync();
        var picture = PhotoApi.Jpeg(400, 500);
        var others = await office.NewPagePhotoAsync("group", group);
        var folders = Folders();

        // The page showed the place empty, or with a photo that has been replaced since.
        foreach (var shown in new Guid?[] { null, Guid.NewGuid() })
        {
            var late = await office.PutPagePhotoAsync("group", picture, group, shown);
            Assert.Equal((HttpStatusCode.Conflict, "catalog.page_photo_put_meanwhile"), (late.StatusCode, await late.ErrorCode()));
        }

        Assert.Equal(others, PhotoAt(await PageAsync(office), "group", group));
        Assert.True(Directory.Exists(FolderOf(others)));
        Assert.Equal(folders, Folders());

        // Taken off since, its place is empty: nobody's photo is lost by the new one.
        await office.DeleteAsync($"{Page}/photos/{others}", Cancel);
        Assert.Equal(HttpStatusCode.OK, (await office.PutPagePhotoAsync("group", picture, group, others)).StatusCode);
    }

    [Fact]
    public async Task Each_group_has_a_photo_of_its_own_shown_only_once_the_store_shows_the_group()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var name = CatalogApi.UniqueName("کوله");
        var group = await office.CreateCategoryAsync(name);
        var other = await office.CreateCategoryAsync();

        var photo = await office.NewPagePhotoAsync("group", group);
        var othersPhoto = await office.NewPagePhotoAsync("group", other);

        // In the panel at once; in the store with the group, once a bag of it is there.
        var place = GroupOf(await PageAsync(office), group);
        Assert.Equal((name, true, false), (place.GetProperty("name").GetString(), place.GetProperty("isActive").GetBoolean(), place.GetProperty("isShown").GetBoolean()));
        Assert.DoesNotContain(photo.ToString(), await _visitor.GetStringAsync("/store/fa/catalog", Cancel), StringComparison.Ordinal);

        var (model, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف"), categoryId = group });
        await office.NewBagAsync(model);
        await office.PostAsync($"{Products}/{model}/show-in-store", null, Cancel);

        Assert.True(GroupOf(await PageAsync(office), group).GetProperty("isShown").GetBoolean());
        var catalog = await CatalogAsync("en");
        var number = await factory.GroupNumberAsync(group);
        var shown = catalog.GetProperty("groups").EnumerateArray().Single(each => each.GetProperty("number").GetInt32() == number);
        Assert.Equal(photo, shown.GetProperty("photo").GetProperty("id").GetGuid());
        Assert.DoesNotContain(othersPhoto.ToString(), catalog.ToString(), StringComparison.Ordinal);

        // Switched off, a group is on no page; here it stays while it has a photo to take off.
        await office.DeactivateAsync($"/panel/catalog/categories/{group}");
        Assert.DoesNotContain(photo.ToString(), await _visitor.GetStringAsync("/store/fa/catalog", Cancel), StringComparison.Ordinal);
        Assert.False(GroupOf(await PageAsync(office), group).GetProperty("isActive").GetBoolean());
        var without = await (await office.DeleteAsync($"{Page}/photos/{photo}", Cancel)).Body();
        Assert.DoesNotContain(group, without.GetProperty("groups").EnumerateArray().Select(each => each.GetProperty("categoryId").GetGuid()));
    }

    [Fact]
    public async Task Only_the_pages_own_places_take_a_photo_and_a_groups_names_its_group()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var picture = PhotoApi.Jpeg(400, 500);

        var nameless = await office.PutPagePhotoAsync("group", picture);
        Assert.Equal("validation.required", await nameless.FieldCodeAsync("categoryId"));
        Assert.Equal("catalog.category_not_found", await (await office.PutPagePhotoAsync("group", picture, Guid.NewGuid())).ErrorCode());
        foreach (var other in new[] { "footer", "9" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await office.PutPagePhotoAsync(other, picture)).StatusCode);
        }

        // A bag's own photo is taken off on its bag, not here.
        var (model, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        var (_, bags) = await office.NewBagAsync(model);
        Assert.Equal("catalog.photo_not_found", await (await office.DeleteAsync($"{Page}/photos/{bags}", Cancel)).ErrorCode());
    }

    [Fact]
    public async Task Two_photos_put_in_one_place_at_once_leave_one_there_and_no_files_of_the_other()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var group = await office.CreateCategoryAsync();
        var moment = new CommandMoment();

        // The same API on the same database, its requests' commands watched (as LedgerTests, 3.9e).
        await using var watched = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Jwt:SigningKey", factory.Services.GetRequiredService<IConfiguration>()["Jwt:SigningKey"]);
            builder.ConfigureTestServices(services => services.ConfigureDbContext<AppDbContext>((provider, options) =>
            {
                if (provider.GetRequiredService<IHttpContextAccessor>().HttpContext is not null)
                {
                    options.AddInterceptors(moment);
                }
            }));
        });
        using var second = watched.CreateClient();
        second.DefaultRequestHeaders.Authorization = office.DefaultRequestHeaders.Authorization;
        var folders = Folders();

        // Another's photo comes in before each command of the request in turn, until it sends no more.
        var answers = new List<string?>();
        do
        {
            Guid? first = null;
            var shown = PhotoAt(await PageAsync(office), "group", group);
            moment.Before(answers.Count + 1, async () => first = await office.NewPagePhotoAsync("group", group));
            var response = await second.PutPagePhotoAsync("group", PhotoApi.Jpeg(400, 500), group, shown);
            var there = PhotoAt(await PageAsync(office), "group", group);

            Assert.NotNull(there);
            Assert.Equal(folders + 1, Folders());
            Assert.True(Directory.Exists(FolderOf(there.Value)));
            if (response.IsSuccessStatusCode)
            {
                answers.Add(null);
            }
            else
            {
                // Refused, so what the other put there stands.
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
                answers.Add(await response.ErrorCode());
                Assert.Equal(first, there);
            }
        }
        while (moment.Command is not null);

        Assert.Contains("catalog.page_photo_put_meanwhile", answers);
        Assert.All(answers, answer => Assert.True(answer is null or "catalog.page_photo_put_meanwhile", answer));
    }

    [Fact]
    public async Task Only_staff_may_and_each_change_is_audited()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        using var contractor = await factory.NewAppContractorAsync(office);
        var picture = PhotoApi.Jpeg(400, 500);
        var photo = await office.NewPagePhotoAsync("checking");

        foreach (var (client, status) in new[] { (contractor.App, HttpStatusCode.Forbidden), (_visitor, HttpStatusCode.Unauthorized) })
        {
            Assert.Equal(status, (await client.GetAsync(Page, Cancel)).StatusCode);
            Assert.Equal(status, (await client.PutPagePhotoAsync("checking", picture)).StatusCode);
            Assert.Equal(status, (await client.DeleteAsync($"{Page}/photos/{photo}", Cancel)).StatusCode);
        }

        Assert.Equal(photo, PhotoAt(await PageAsync(office), "checking"));
        await office.DeleteAsync($"{Page}/photos/{photo}", Cancel);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = photo.ToString();
        var entries = await db.AuditEntries.AsNoTracking()
            .Where(entry => entry.EntityType == "store_page_photos" && entry.EntityId == id)
            .Select(entry => entry.Action)
            .ToListAsync(Cancel);
        Assert.Equal([AuditAction.Created, AuditAction.Updated], entries.Order());
    }

    private int Folders() => Directory.Exists(factory.PhotosDirectory) ? Directory.GetDirectories(factory.PhotosDirectory).Length : 0;

    private string FolderOf(Guid photo) => Path.Combine(factory.PhotosDirectory, photo.ToString());

    private void AssertGone(Guid photo) => Assert.False(Directory.Exists(FolderOf(photo)));

    private static async Task<JsonElement> PageAsync(HttpClient office)
    {
        var response = await office.GetAsync(Page, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private async Task<JsonElement> CatalogAsync(string locale)
    {
        var response = await _visitor.GetAsync($"/store/{locale}/catalog", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }
}
