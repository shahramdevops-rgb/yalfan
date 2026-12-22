using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Store;

/// <summary>
/// The store's door (task 11.1, ADR 0060): what it shows of the catalog, in which language, to
/// whom, and for how long it may be kept; and the panel's switch that puts a model in it. The
/// tests of a class share one database, so each looks only at the models it made.
/// </summary>
public sealed class StoreTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Products = "/panel/catalog/products";

    private static readonly string[] SmallAndLarge = ["کوچک", "بزرگ"];

    private readonly HttpClient _visitor = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task A_new_model_is_shown_only_once_turned_on_and_hidden_again_when_turned_off()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await NewModelAsync(office);

        Assert.False((await (await office.GetAsync($"{Products}/{id}", Cancel)).Body()).GetProperty("isInStore").GetBoolean());
        Assert.DoesNotContain(number, await CatalogNumbersAsync("fa"));
        await AssertNotFoundAsync($"/store/fa/bags/{number}");

        var shown = await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        Assert.True((await shown.Body()).GetProperty("isInStore").GetBoolean());
        Assert.Contains(number, await CatalogNumbersAsync("fa"));
        Assert.Equal(HttpStatusCode.OK, (await _visitor.GetAsync($"/store/fa/bags/{number}", Cancel)).StatusCode);

        var hidden = await office.PostAsync($"{Products}/{id}/hide-from-store", null, Cancel);

        Assert.False((await hidden.Body()).GetProperty("isInStore").GetBoolean());
        Assert.DoesNotContain(number, await CatalogNumbersAsync("fa"));
        await AssertNotFoundAsync($"/store/fa/bags/{number}");
    }

    [Fact]
    public async Task A_model_switched_off_is_hidden_and_comes_back_with_its_store_switch_kept()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await NewModelAsync(office);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        await office.DeactivateAsync($"{Products}/{id}");

        Assert.DoesNotContain(number, await CatalogNumbersAsync("fa"));
        await AssertNotFoundAsync($"/store/fa/bags/{number}");

        Assert.Equal(HttpStatusCode.OK, (await office.PostAsync($"{Products}/{id}/activate", null, Cancel)).StatusCode);

        Assert.Contains(number, await CatalogNumbersAsync("fa"));
    }

    [Fact]
    public async Task A_hidden_model_and_a_number_no_model_has_get_the_same_answer()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (_, hidden) = await NewModelAsync(office);

        var forHidden = await _visitor.GetAsync($"/store/fa/bags/{hidden}", Cancel);
        var forMissing = await _visitor.GetAsync("/store/fa/bags/999999", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, forHidden.StatusCode);
        Assert.Equal(forHidden.StatusCode, forMissing.StatusCode);
        Assert.Equal("store.bag_not_found", await forHidden.ErrorCode());
        Assert.Equal(await forHidden.ErrorCode(), await forMissing.ErrorCode());
    }

    [Fact]
    public async Task Only_bags_still_made_are_shown_and_a_model_with_none_is_left_out()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var canvas = await office.CreateFabricAsync();
        var oldFabric = await office.CreateFabricAsync();
        var black = await office.CreateColourAsync();
        var oldColour = await office.CreateColourAsync();
        var brown = await office.CreateColourAsync();
        var (id, number) = await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            variants = new[]
            {
                new { fabricId = canvas, colourId = black },
                new { fabricId = oldFabric, colourId = black },
                new { fabricId = canvas, colourId = oldColour },
                new { fabricId = canvas, colourId = brown },
            },
        });
        var brownBag = (await (await office.GetAsync($"{Products}/{id}", Cancel)).Body())
            .GetProperty("variants").EnumerateArray()
            .Single(v => v.GetProperty("colour").GetProperty("id").GetGuid() == brown)
            .GetProperty("id").GetGuid();
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        await office.DeactivateAsync($"/panel/catalog/fabrics/{oldFabric}");
        await office.DeactivateAsync($"/panel/catalog/colours/{oldColour}");
        await office.PostAsync($"{Products}/{id}/variants/{brownBag}/deactivate", null, Cancel);

        var bag = await ReadAsync($"/store/fa/bags/{number}");
        var pattern = Assert.Single(bag.GetProperty("patterns").EnumerateArray());
        Assert.Equal(canvas, pattern.GetProperty("fabric").GetProperty("id").GetGuid());
        Assert.Equal(black, pattern.GetProperty("colour").GetProperty("id").GetGuid());
        Assert.Equal(1, pattern.GetProperty("key").GetInt32());

        // The catalog's lists hold only what a shown bag uses, for the filters.
        var catalog = await ReadAsync("/store/fa/catalog");
        var listed = Summary(catalog, number);
        Assert.Equal(1, Assert.Single(listed.GetProperty("patterns").EnumerateArray()).GetProperty("key").GetInt32());
        Assert.Contains(canvas, Ids(catalog, "fabrics"));
        Assert.DoesNotContain(oldFabric, Ids(catalog, "fabrics"));
        Assert.DoesNotContain(oldColour, Ids(catalog, "colours"));
        Assert.DoesNotContain(brown, Ids(catalog, "colours"));

        // Its last shown bag switched off: nothing left to choose, so the model is left out.
        var blackBag = (await (await office.GetAsync($"{Products}/{id}", Cancel)).Body())
            .GetProperty("variants").EnumerateArray()
            .Single(v => v.GetProperty("fabric").GetProperty("id").GetGuid() == canvas
                && v.GetProperty("colour").GetProperty("id").GetGuid() == black)
            .GetProperty("id").GetGuid();
        await office.PostAsync($"{Products}/{id}/variants/{blackBag}/deactivate", null, Cancel);

        Assert.DoesNotContain(number, await CatalogNumbersAsync("fa"));
        await AssertNotFoundAsync($"/store/fa/bags/{number}");
    }

    [Fact]
    public async Task A_pattern_keeps_its_key_and_lists_the_sizes_it_is_shown_in_by_the_models_order()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var canvas = await office.CreateFabricAsync();
        var black = await office.CreateColourAsync();
        var brown = await office.CreateColourAsync();
        var (id, number) = await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کوله"),
            sizes = SmallAndLarge,
            variants = new[]
            {
                new { fabricId = canvas, colourId = black, size = "کوچک" },
                new { fabricId = canvas, colourId = black, size = "بزرگ" },
                new { fabricId = canvas, colourId = brown, size = "بزرگ" },
            },
        });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        var bag = await ReadAsync($"/store/fa/bags/{number}");

        Assert.Equal(SmallAndLarge, bag.GetProperty("sizes").EnumerateArray().Select(s => s.GetProperty("name").GetProperty("text").GetString()));
        var small = bag.GetProperty("sizes")[0].GetProperty("id").GetGuid();
        var large = bag.GetProperty("sizes")[1].GetProperty("id").GetGuid();
        var patterns = bag.GetProperty("patterns").EnumerateArray().ToList();
        Assert.Equal([1, 3], patterns.Select(p => p.GetProperty("key").GetInt32()));
        Assert.Equal([(small, 1), (large, 2)], SizesOf(patterns[0]));
        Assert.Equal([(large, 3)], SizesOf(patterns[1]));

        // The sizes dragged into a new order: each pattern follows the model's order.
        await office.PutAsJsonAsync($"{Products}/{id}/sizes/order", new { sizeIds = new[] { large, small } }, Cancel);

        bag = await ReadAsync($"/store/fa/bags/{number}");

        Assert.Equal([large, small], bag.GetProperty("sizes").EnumerateArray().Select(s => s.GetProperty("id").GetGuid()));
        Assert.Equal([(large, 2), (small, 1)], SizesOf(bag.GetProperty("patterns")[0]));

        // The small black bag is no longer made: the pattern keeps its key, now in one size, and
        // the model shows no size that no shown bag is made in.
        var model = await (await office.GetAsync($"{Products}/{id}", Cancel)).Body();
        var smallBlack = model.GetProperty("variants").EnumerateArray().First().GetProperty("id").GetGuid();
        await office.PostAsync($"{Products}/{id}/variants/{smallBlack}/deactivate", null, Cancel);

        bag = await ReadAsync($"/store/fa/bags/{number}");

        Assert.Equal([large], bag.GetProperty("sizes").EnumerateArray().Select(s => s.GetProperty("id").GetGuid()));
        patterns = bag.GetProperty("patterns").EnumerateArray().ToList();
        Assert.Equal([1, 3], patterns.Select(p => p.GetProperty("key").GetInt32()));
        Assert.Equal([(large, 2)], SizesOf(patterns[0]));
    }

    [Fact]
    public async Task A_patterns_photos_come_in_their_order_and_a_card_has_its_first_two()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var fabric = await office.CreateFabricAsync();
        var black = await office.CreateColourAsync();
        var bare = await office.CreateColourAsync();
        var (id, number) = await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            variants = new[] { new { fabricId = fabric, colourId = black }, new { fabricId = fabric, colourId = bare } },
        });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        List<Guid> added = [];
        for (var i = 0; i < 4; i++)
        {
            added.Add(await office.AddPhotoAsync(id, fabric, black));
        }

        Assert.Equal(HttpStatusCode.OK, (await office.DeleteAsync($"{Products}/{id}/photos/{added[1]}", Cancel)).StatusCode);
        Guid[] order = [added[3], added[0], added[2]];
        var reordered = await office.PutAsJsonAsync($"{Products}/{id}/photos/order", new { fabricId = fabric, colourId = black, photoIds = order }, Cancel);
        Assert.Equal(HttpStatusCode.OK, reordered.StatusCode);

        var bag = await ReadAsync($"/store/fa/bags/{number}");
        var patterns = bag.GetProperty("patterns").EnumerateArray().ToList();
        var blackPhotos = PatternOf(patterns, black).GetProperty("photos");
        Assert.Equal(order, PhotoIdsOf(blackPhotos));
        Assert.Empty(PhotoIdsOf(PatternOf(patterns, bare).GetProperty("photos")));

        // Its own size, and the widths it is made in (ADR 0067 point 12): a picture 400 wide is not enlarged.
        var main = blackPhotos[0];
        Assert.Equal(400, main.GetProperty("width").GetInt32());
        Assert.Equal(500, main.GetProperty("height").GetInt32());
        Assert.Equal([360, 400], main.GetProperty("widths").EnumerateArray().Select(w => w.GetInt32()));

        // A card shows the main photo, and the next under the pointer: only those two.
        var card = Summary(await ReadAsync("/store/fa/catalog"), number).GetProperty("patterns").EnumerateArray().ToList();
        Assert.Equal(order[..2], PhotoIdsOf(card.Single(p => p.GetProperty("colourId").GetGuid() == black).GetProperty("photos")));
        Assert.Empty(PhotoIdsOf(card.Single(p => p.GetProperty("colourId").GetGuid() == bare).GetProperty("photos")));
    }

    [Fact]
    public async Task A_photo_of_a_bag_no_longer_made_is_never_named_to_the_public()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var fabric = await office.CreateFabricAsync();
        var black = await office.CreateColourAsync();
        var brown = await office.CreateColourAsync();
        var (id, number) = await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            variants = new[] { new { fabricId = fabric, colourId = black }, new { fabricId = fabric, colourId = brown } },
        });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var shown = await office.AddPhotoAsync(id, fabric, black);
        var unmade = await office.AddPhotoAsync(id, fabric, brown);
        var brownBag = (await (await office.GetAsync($"{Products}/{id}", Cancel)).Body())
            .GetProperty("variants").EnumerateArray()
            .Single(v => v.GetProperty("colour").GetProperty("id").GetGuid() == brown)
            .GetProperty("id").GetGuid();

        await office.PostAsync($"{Products}/{id}/variants/{brownBag}/deactivate", null, Cancel);

        var answers = await _visitor.GetStringAsync($"/store/fa/bags/{number}", Cancel)
            + await _visitor.GetStringAsync("/store/fa/catalog", Cancel);
        Assert.Contains(shown.ToString(), answers, StringComparison.Ordinal);
        Assert.DoesNotContain(unmade.ToString(), answers, StringComparison.Ordinal);

        // Nor of a model taken out of the store.
        await office.PostAsync($"{Products}/{id}/hide-from-store", null, Cancel);
        Assert.DoesNotContain(shown.ToString(), await _visitor.GetStringAsync("/store/fa/catalog", Cancel), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_model_without_sizes_has_patterns_without_sizes()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await NewModelAsync(office);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        var bag = await ReadAsync($"/store/fa/bags/{number}");

        Assert.Empty(bag.GetProperty("sizes").EnumerateArray());
        Assert.Empty(Assert.Single(bag.GetProperty("patterns").EnumerateArray()).GetProperty("sizes").EnumerateArray());
    }

    [Fact]
    public async Task Every_text_comes_in_the_asked_language_or_in_persian_with_the_language_it_is_in()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var group = await office.CreateCategoryAsync();
        var canvas = await office.CreateFabricAsync();
        var black = await office.CreateColourAsync();
        var persianName = CatalogApi.UniqueName("کیف دستی");
        var (id, number) = await office.CreateProductAsync(new
        {
            name = persianName,
            description = "دو جیب",
            categoryId = group,
            variants = new[] { new { fabricId = canvas, colourId = black } },
        });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        // No screen writes Arabic or English yet (11.5), so their rows are put in as the database
        // holds them. The model's Arabic row has a description; its English row has none.
        await ExecuteAsync(
            "insert into product_translations (product_id, locale, name, description) values (@id, 'ar', 'حقيبة يد', 'جيبان')", id);
        await ExecuteAsync("insert into product_translations (product_id, locale, name) values (@id, 'en', 'Hand bag')", id);
        await ExecuteAsync("insert into fabric_translations (fabric_id, locale, name) values (@id, 'ar', 'قماش')", canvas);
        await ExecuteAsync("insert into category_translations (category_id, locale, name) values (@id, 'en', 'Hand bags')", group);

        var arabic = await ReadAsync($"/store/ar/bags/{number}");
        AssertText(arabic.GetProperty("name"), "حقيبة يد", "ar");
        AssertText(arabic.GetProperty("description"), "جيبان", "ar");
        var pattern = arabic.GetProperty("patterns")[0];
        AssertText(pattern.GetProperty("fabric").GetProperty("name"), "قماش", "ar");
        Assert.Equal("fa", pattern.GetProperty("colour").GetProperty("name").GetProperty("lang").GetString());
        Assert.Equal("fa", arabic.GetProperty("group").GetProperty("name").GetProperty("lang").GetString());

        // Each text on its own: an English name with no English description shows the Persian one.
        var english = await ReadAsync($"/store/en/bags/{number}");
        AssertText(english.GetProperty("name"), "Hand bag", "en");
        AssertText(english.GetProperty("description"), "دو جیب", "fa");
        AssertText(english.GetProperty("group").GetProperty("name"), "Hand bags", "en");
        Assert.Equal("fa", english.GetProperty("patterns")[0].GetProperty("fabric").GetProperty("name").GetProperty("lang").GetString());

        // The catalog speaks the same way.
        var catalog = await ReadAsync("/store/ar/catalog");
        AssertText(Summary(catalog, number).GetProperty("name"), "حقيبة يد", "ar");
        AssertText(Option(catalog, "fabrics", canvas).GetProperty("name"), "قماش", "ar");
        Assert.Equal("fa", Option(catalog, "groups", group).GetProperty("name").GetProperty("lang").GetString());
        AssertText(Summary(await ReadAsync("/store/fa/catalog"), number).GetProperty("name"), persianName, "fa");
    }

    [Fact]
    public async Task A_size_comes_in_the_asked_language_or_in_persian()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var canvas = await office.CreateFabricAsync();
        var black = await office.CreateColourAsync();
        var (id, number) = await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کوله"),
            sizes = SmallAndLarge,
            variants = new[]
            {
                new { fabricId = canvas, colourId = black, size = "کوچک" },
                new { fabricId = canvas, colourId = black, size = "بزرگ" },
            },
        });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var small = (await ReadAsync($"/store/fa/bags/{number}")).GetProperty("sizes")[0].GetProperty("id").GetGuid();

        await ExecuteAsync("insert into product_size_translations (product_size_id, locale, name) values (@id, 'en', 'Small')", small);

        var sizes = (await ReadAsync($"/store/en/bags/{number}")).GetProperty("sizes");
        AssertText(sizes[0].GetProperty("name"), "Small", "en");
        AssertText(sizes[1].GetProperty("name"), "بزرگ", "fa");
    }

    [Fact]
    public async Task What_only_a_hidden_model_uses_is_not_in_the_catalogs_lists()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var group = await office.CreateCategoryAsync();
        var fabric = await office.CreateFabricAsync();
        var colour = await office.CreateColourAsync();
        await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            categoryId = group,
            variants = new[] { new { fabricId = fabric, colourId = colour } },
        });

        var catalog = await ReadAsync("/store/fa/catalog");

        Assert.DoesNotContain(group, Ids(catalog, "groups"));
        Assert.DoesNotContain(fabric, Ids(catalog, "fabrics"));
        Assert.DoesNotContain(colour, Ids(catalog, "colours"));
    }

    [Fact]
    public async Task A_bag_in_an_inactive_group_is_shown_with_no_group()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var group = await office.CreateCategoryAsync();
        var (id, number) = await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            categoryId = group,
            variants = new[] { new { fabricId = await office.CreateFabricAsync(), colourId = await office.CreateColourAsync() } },
        });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        Assert.Equal(group, Summary(await ReadAsync("/store/fa/catalog"), number).GetProperty("groupId").GetGuid());

        await office.DeactivateAsync($"/panel/catalog/categories/{group}");

        var catalog = await ReadAsync("/store/fa/catalog");
        Assert.Equal(JsonValueKind.Null, Summary(catalog, number).GetProperty("groupId").ValueKind);
        Assert.DoesNotContain(group, Ids(catalog, "groups"));
        Assert.Equal(JsonValueKind.Null, (await ReadAsync($"/store/fa/bags/{number}")).GetProperty("group").ValueKind);
    }

    [Fact]
    public async Task The_catalog_lists_the_newest_model_first()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (first, firstNumber) = await NewModelAsync(office);
        var (second, secondNumber) = await NewModelAsync(office);
        await office.PostAsync($"{Products}/{first}/show-in-store", null, Cancel);
        await office.PostAsync($"{Products}/{second}/show-in-store", null, Cancel);

        var numbers = await CatalogNumbersAsync("fa");

        Assert.True(numbers.IndexOf(secondNumber) < numbers.IndexOf(firstNumber));
    }

    [Theory]
    [InlineData("/store/de/catalog")]
    [InlineData("/store/de/bags/101")]
    [InlineData("/store/FA/catalog")]
    public async Task A_language_the_store_does_not_have_is_a_page_that_does_not_exist(string path)
    {
        var response = await _visitor.GetAsync(path, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("store.locale_unknown", await response.ErrorCode());
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("GET", "/store/fa/bags/abc")]
    [InlineData("GET", "/store/fa/bags/99999999999")]
    [InlineData("GET", "/store/fa/nothing")]
    [InlineData("POST", "/store/fa/catalog")]
    public async Task An_address_of_the_store_no_route_answers_is_not_kept_either(string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        var response = await _visitor.SendAsync(request, Cancel);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task The_store_needs_no_login_and_only_a_found_page_may_be_kept_for_a_minute()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await NewModelAsync(office);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        var catalog = await _visitor.GetAsync("/store/en/catalog", Cancel);
        var bag = await _visitor.GetAsync($"/store/en/bags/{number}", Cancel);
        var missing = await _visitor.GetAsync("/store/en/bags/999999", Cancel);
        var panel = await office.GetAsync($"{Products}/{id}", Cancel);

        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
        Assert.Equal("public, max-age=60", catalog.Headers.CacheControl?.ToString());
        Assert.Equal("public, max-age=60", bag.Headers.CacheControl?.ToString());
        Assert.Equal("no-store", missing.Headers.CacheControl?.ToString());
        Assert.Equal("no-store", panel.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task The_store_sends_nothing_of_the_workshops_own()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            description = "دو جیب",
            categoryId = await office.CreateCategoryAsync(),
            sizes = SmallAndLarge,
            variants = new[] { new { fabricId = await office.CreateFabricAsync(), colourId = await office.CreateColourAsync(), size = "کوچک" } },
        });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        var names = PropertyNames(await ReadAsync($"/store/fa/bags/{number}"))
            .Concat(PropertyNames(await ReadAsync("/store/fa/catalog")))
            .ToHashSet();

        // Every name the two answers use, so a new field is a change to this list and to the
        // committed contract (web/store/openapi/store.json), never a quiet addition.
        string[] allowed =
        [
            "number", "name", "description", "group", "groupId", "sizes", "sizeId", "patterns", "key", "fabric", "fabricId",
            "colour", "colourId", "id", "text", "lang", "groups", "fabrics", "colours", "bags", "photos", "width", "height",
            "widths",
        ];
        Assert.Empty(names.Except(allowed));
        Assert.DoesNotContain(id.ToString(), (await _visitor.GetStringAsync($"/store/fa/bags/{number}", Cancel)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_staff_turn_the_store_switch_and_each_turn_is_audited()
    {
        using var client = factory.CreateBrowserClient();
        var operatorSession = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var (id, number) = await NewModelAsync(client);
        using var contractor = await factory.NewAppContractorAsync(client);

        var byContractor = await contractor.App.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var byVisitor = await _visitor.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, byContractor.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, byVisitor.StatusCode);
        Assert.DoesNotContain(number, await CatalogNumbersAsync("fa"));

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"{Products}/{id}/show-in-store", null, Cancel)).StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entityId = id.ToString();
        var update = await db.AuditEntries.AsNoTracking()
            .SingleAsync(e => e.Action == AuditAction.Updated && e.EntityType == "products" && e.EntityId == entityId, Cancel);
        Assert.Equal(operatorSession.User.Id, update.UserId);
        using var changes = JsonDocument.Parse(update.Changes);
        var change = changes.RootElement.GetProperty("isInStore");
        Assert.False(change.GetProperty("old").GetBoolean());
        Assert.True(change.GetProperty("new").GetBoolean());
    }

    private static async Task<(Guid Id, int Number)> NewModelAsync(HttpClient office) =>
        await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            variants = new[] { new { fabricId = await office.CreateFabricAsync(), colourId = await office.CreateColourAsync() } },
        });

    private async Task<JsonElement> ReadAsync(string path)
    {
        var response = await _visitor.GetAsync(path, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private async Task<List<int>> CatalogNumbersAsync(string locale) =>
        (await ReadAsync($"/store/{locale}/catalog")).GetProperty("bags").EnumerateArray()
            .Select(bag => bag.GetProperty("number").GetInt32())
            .ToList();

    private async Task AssertNotFoundAsync(string path)
    {
        var response = await _visitor.GetAsync(path, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("store.bag_not_found", await response.ErrorCode());
    }

    private static JsonElement Summary(JsonElement catalog, int number) =>
        catalog.GetProperty("bags").EnumerateArray().Single(bag => bag.GetProperty("number").GetInt32() == number);

    private static JsonElement Option(JsonElement catalog, string list, Guid id) =>
        catalog.GetProperty(list).EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == id);

    private static List<Guid> Ids(JsonElement catalog, string list) =>
        catalog.GetProperty(list).EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();

    private static JsonElement PatternOf(List<JsonElement> patterns, Guid colour) =>
        patterns.Single(p => p.GetProperty("colour").GetProperty("id").GetGuid() == colour);

    private static List<Guid> PhotoIdsOf(JsonElement photos) =>
        photos.EnumerateArray().Select(photo => photo.GetProperty("id").GetGuid()).ToList();

    private static List<(Guid SizeId, int Key)> SizesOf(JsonElement pattern) =>
        pattern.GetProperty("sizes").EnumerateArray()
            .Select(size => (size.GetProperty("sizeId").GetGuid(), size.GetProperty("key").GetInt32()))
            .ToList();

    private static void AssertText(JsonElement text, string expected, string lang)
    {
        Assert.Equal(expected, text.GetProperty("text").GetString());
        Assert.Equal(lang, text.GetProperty("lang").GetString());
    }

    /// <summary>Every property name anywhere in an answer.</summary>
    private static IEnumerable<string> PropertyNames(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(p => PropertyNames(p.Value).Prepend(p.Name)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(PropertyNames),
        _ => [],
    };

    private async Task ExecuteAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Cancel));
    }
}
