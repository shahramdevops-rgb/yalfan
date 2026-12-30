using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Store;

/// <summary>
/// The store's door (task 11.1, ADR 0060; its bags from their photos, task 11.4i): what it shows of the catalog, in which language, to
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
    public async Task A_model_is_shown_only_with_a_bag_made_by_its_photos_and_left_out_when_none_is_left()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        // Turned on, but nothing to show yet: a model's bags come from its photos.
        Assert.DoesNotContain(number, await CatalogNumbersAsync("fa"));
        await AssertNotFoundAsync($"/store/fa/bags/{number}");

        var (first, firstPhoto) = await office.NewBagAsync(id);
        var (_, secondPhoto) = await office.NewBagAsync(id);

        var bag = await ReadAsync($"/store/fa/bags/{number}");
        Assert.Equal([1, 2], bag.GetProperty("patterns").EnumerateArray().Select(p => p.GetProperty("key").GetInt32()));
        Assert.Equal([1, 2], PatternsOf(Summary(await ReadAsync("/store/fa/catalog"), number)).Select(p => p.GetProperty("key").GetInt32()));

        // A bag whose photos are all taken off is gone; the other keeps its key, never moved down.
        await office.DeleteAsync($"{Products}/{id}/photos/{firstPhoto}", Cancel);

        bag = await ReadAsync($"/store/fa/bags/{number}");
        Assert.Equal(2, Assert.Single(bag.GetProperty("patterns").EnumerateArray()).GetProperty("key").GetInt32());
        Assert.DoesNotContain(first.ToString(), await _visitor.GetStringAsync($"/store/fa/bags/{number}", Cancel), StringComparison.Ordinal);

        await office.DeleteAsync($"{Products}/{id}/photos/{secondPhoto}", Cancel);

        Assert.DoesNotContain(number, await CatalogNumbersAsync("fa"));
        await AssertNotFoundAsync($"/store/fa/bags/{number}");
    }

    [Fact]
    public async Task Every_bag_is_offered_in_every_size_of_its_model_in_the_models_order()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });
        await office.NewBagAsync(id);
        await office.NewBagAsync(id);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        var bag = await ReadAsync($"/store/fa/bags/{number}");

        Assert.Equal(SmallAndLarge, bag.GetProperty("sizes").EnumerateArray().Select(s => s.GetProperty("name").GetProperty("text").GetString()));
        var small = bag.GetProperty("sizes")[0].GetProperty("id").GetGuid();
        var large = bag.GetProperty("sizes")[1].GetProperty("id").GetGuid();

        await office.PutAsJsonAsync($"{Products}/{id}/sizes/order", new { sizeIds = new[] { large, small } }, Cancel);

        bag = await ReadAsync($"/store/fa/bags/{number}");
        Assert.Equal([large, small], bag.GetProperty("sizes").EnumerateArray().Select(s => s.GetProperty("id").GetGuid()));
        Assert.Equal(2, bag.GetProperty("patterns").GetArrayLength());
    }

    [Fact]
    public async Task A_bags_photos_come_in_their_order_and_a_card_has_its_first_two()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var (bag, firstPhoto) = await office.NewBagAsync(id);
        List<Guid> added = [firstPhoto];
        for (var i = 0; i < 3; i++)
        {
            added.Add(await office.AddPhotoAsync(id, bag));
        }

        var (other, otherPhoto) = await office.NewBagAsync(id);

        Assert.Equal(HttpStatusCode.OK, (await office.DeleteAsync($"{Products}/{id}/photos/{added[1]}", Cancel)).StatusCode);
        Guid[] order = [added[3], added[0], added[2]];
        var reordered = await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/photos/order", new { photoIds = order }, Cancel);
        Assert.Equal(HttpStatusCode.OK, reordered.StatusCode);

        var page = await ReadAsync($"/store/fa/bags/{number}");
        var patterns = page.GetProperty("patterns").EnumerateArray().ToList();
        var photos = patterns[0].GetProperty("photos");
        Assert.Equal(order, PhotoIdsOf(photos));
        Assert.Equal([otherPhoto], PhotoIdsOf(patterns[1].GetProperty("photos")));

        // Its own size, and the widths it is made in (ADR 0067 point 12): a picture 400 wide is not enlarged.
        var main = photos[0];
        Assert.Equal(400, main.GetProperty("width").GetInt32());
        Assert.Equal(500, main.GetProperty("height").GetInt32());
        Assert.Equal([360, 400], main.GetProperty("widths").EnumerateArray().Select(w => w.GetInt32()));

        // A card shows the main photo, and the next under the pointer: only those two.
        var cards = PatternsOf(Summary(await ReadAsync("/store/fa/catalog"), number));
        Assert.Equal(order[..2], PhotoIdsOf(cards[0].GetProperty("photos")));
        Assert.Equal([otherPhoto], PhotoIdsOf(cards[1].GetProperty("photos")));

        // Nor is any photo of a model taken out of the store named.
        await office.PostAsync($"{Products}/{id}/hide-from-store", null, Cancel);
        var catalog = await _visitor.GetStringAsync("/store/fa/catalog", Cancel);
        Assert.All(order.Append(otherPhoto), photo => Assert.DoesNotContain(photo.ToString(), catalog, StringComparison.Ordinal));
        Assert.DoesNotContain(other.ToString(), catalog, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_bags_colours_are_its_main_photos_guess_and_the_catalog_lists_them_in_their_fixed_order()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var kilim = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Catalog", "Photos", "kilim.jpg"), Cancel);
        var made = await (await office.SendPhotoAsync(id, bag: null, kilim)).Body();
        var bag = Assert.Single(PhotoApi.BagIds(made));
        var kilimPhoto = Assert.Single(PhotoApi.PhotoIds(made, bag));
        var grey = await office.AddPhotoAsync(id, bag);

        var colours = ColoursOf(Assert.Single((await ReadAsync($"/store/fa/bags/{number}")).GetProperty("patterns").EnumerateArray()));
        Assert.Contains("red", colours);
        Assert.Contains("brown", colours);
        var catalog = await ReadAsync("/store/en/catalog");
        Assert.Equal(colours, ColoursOf(Assert.Single(PatternsOf(Summary(catalog, number)))));
        var listed = catalog.GetProperty("colours").EnumerateArray().Select(c => c.GetString()!).ToList();
        Assert.All(colours, colour => Assert.Contains(colour, listed));
        string[] thirteen = ["black", "white", "grey", "cream", "brown", "red", "orange", "yellow", "green", "blue", "navy", "pink", "purple"];
        Assert.Equal(listed.OrderBy(colour => Array.IndexOf(thirteen, colour)), listed);

        // Another photo dragged first: the bag has its colours now, a grey of noise.
        await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/photos/order", new { photoIds = new[] { grey, kilimPhoto } }, Cancel);

        var now = ColoursOf(Assert.Single((await ReadAsync($"/store/fa/bags/{number}")).GetProperty("patterns").EnumerateArray()));
        Assert.DoesNotContain("red", now);
    }

    [Fact]
    public async Task A_bags_colours_put_right_in_the_panel_are_the_ones_the_store_shows_and_lists()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var kilim = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Catalog", "Photos", "kilim.jpg"), Cancel);
        var bag = Assert.Single(PhotoApi.BagIds(await (await office.SendPhotoAsync(id, bag: null, kilim)).Body()));

        string[] chosen = ["purple", "yellow"];
        var putRight = await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/colours", new { colours = chosen }, Cancel);
        Assert.Equal(HttpStatusCode.OK, putRight.StatusCode);

        foreach (var locale in new[] { "fa", "ar", "en" })
        {
            var page = Assert.Single((await ReadAsync($"/store/{locale}/bags/{number}")).GetProperty("patterns").EnumerateArray());
            Assert.Equal(chosen, ColoursOf(page));
            var catalog = await ReadAsync($"/store/{locale}/catalog");
            Assert.Equal(chosen, ColoursOf(Assert.Single(PatternsOf(Summary(catalog, number)))));
            var listed = catalog.GetProperty("colours").EnumerateArray().Select(c => c.GetString()!).ToList();
            Assert.Contains("purple", listed);
            Assert.Contains("yellow", listed);
        }
    }

    [Fact]
    public async Task A_bag_sold_out_is_still_shown_and_said_so_in_every_language_until_it_can_be_bought_again()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await NewModelAsync(office);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var (second, _) = await office.NewBagAsync(id);

        await office.PostAsync($"{Products}/{id}/patterns/{second}/mark-sold-out", null, Cancel);
        foreach (var locale in new[] { "fa", "ar", "en" })
        {
            Assert.Equal("No Yes", await SoldOutAsync(locale));
        }

        await office.PostAsync($"{Products}/{id}/patterns/{second}/mark-available", null, Cancel);
        Assert.Equal("No No", await SoldOutAsync("fa"));

        // The same on the model's page and in the catalog, which the lists and the cart read.
        async Task<string> SoldOutAsync(string locale)
        {
            var page = Read((await ReadAsync($"/store/{locale}/bags/{number}")).GetProperty("patterns").EnumerateArray());
            Assert.Equal(page, Read(PatternsOf(Summary(await ReadAsync($"/store/{locale}/catalog"), number))));
            return page;
        }

        static string Read(IEnumerable<JsonElement> bags) =>
            string.Join(' ', bags.Select(bag => bag.GetProperty("isSoldOut").GetBoolean() ? "Yes" : "No"));
    }

    [Fact]
    public async Task A_bags_fabric_is_named_when_the_workshop_said_it_even_once_switched_off_and_else_nothing()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var (bag, _) = await office.NewBagAsync(id);
        var suede = await office.CreateFabricAsync();

        var page = await ReadAsync($"/store/fa/bags/{number}");
        Assert.Equal(JsonValueKind.Null, page.GetProperty("patterns")[0].GetProperty("fabric").ValueKind);
        Assert.Equal(JsonValueKind.Null, PatternsOf(Summary(await ReadAsync("/store/fa/catalog"), number))[0].GetProperty("fabricId").ValueKind);

        await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/fabric", new { fabricId = suede }, Cancel);
        await office.DeactivateAsync($"/panel/catalog/fabrics/{suede}");

        page = await ReadAsync($"/store/fa/bags/{number}");
        Assert.Equal(suede, page.GetProperty("patterns")[0].GetProperty("fabric").GetProperty("id").GetGuid());
        var catalog = await ReadAsync("/store/fa/catalog");
        Assert.Equal(suede, PatternsOf(Summary(catalog, number))[0].GetProperty("fabricId").GetGuid());
        Assert.Contains(suede, Ids(catalog, "fabrics"));
    }

    [Fact]
    public async Task A_bags_prints_are_in_the_catalog_while_switched_on_and_never_on_its_page()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var (bag, _) = await office.NewBagAsync(id);
        var (kilimId, leopardId) = (await office.CreatePrintAsync(), await office.CreatePrintAsync());
        var (kilim, leopard) = (await factory.PrintNumberAsync(kilimId), await factory.PrintNumberAsync(leopardId));
        var unused = await factory.PrintNumberAsync(await office.CreatePrintAsync());
        var english = CatalogApi.UniqueName("Leopard");

        Assert.Empty(PrintsOf(PatternsOf(Summary(await ReadAsync("/store/fa/catalog"), number))[0]));

        await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/prints", new { printIds = new[] { leopardId, kilimId } }, Cancel);
        await office.PutAsJsonAsync($"/panel/catalog/prints/{leopardId}/translations/en", new { name = english }, Cancel);

        var catalog = await ReadAsync("/store/en/catalog");
        Assert.Equal([kilim, leopard], PrintsOf(PatternsOf(Summary(catalog, number))[0]));
        AssertText(Tag(catalog, "prints", leopard).GetProperty("name"), english, "en");
        Assert.Equal("fa", Tag(catalog, "prints", kilim).GetProperty("name").GetProperty("lang").GetString());
        Assert.DoesNotContain(unused, Numbers(catalog, "prints"));

        // Switched off, it is neither offered nor on the bag; back on, the bag has it again, told by nobody.
        await office.DeactivateAsync($"/panel/catalog/prints/{kilimId}");
        catalog = await ReadAsync("/store/fa/catalog");
        Assert.Equal([leopard], PrintsOf(PatternsOf(Summary(catalog, number))[0]));
        Assert.DoesNotContain(kilim, Numbers(catalog, "prints"));
        await office.PostAsync($"/panel/catalog/prints/{kilimId}/activate", null, Cancel);
        Assert.Equal([kilim, leopard], PrintsOf(PatternsOf(Summary(await ReadAsync("/store/fa/catalog"), number))[0]));

        // Only for finding a bag (the developer, 1405/09/28), so its page is not sent them.
        Assert.DoesNotContain("print", string.Concat(PropertyNames(await ReadAsync($"/store/fa/bags/{number}"))), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_model_without_sizes_has_none()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await NewModelAsync(office);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        var bag = await ReadAsync($"/store/fa/bags/{number}");

        Assert.Empty(bag.GetProperty("sizes").EnumerateArray());
        Assert.Single(bag.GetProperty("patterns").EnumerateArray());
    }

    [Fact]
    public async Task Every_text_comes_in_the_asked_language_or_in_persian_with_the_language_it_is_in()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var group = await office.CreateCategoryAsync();
        var canvas = await office.CreateFabricAsync();
        var persianName = CatalogApi.UniqueName("کیف دستی");
        var (id, number) = await office.CreateProductAsync(new { name = persianName, description = "دو جیب", categoryId = group });
        var (bag, _) = await office.NewBagAsync(id);
        await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/fabric", new { fabricId = canvas }, Cancel);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        // As the panel types them (11.5c). The model's Arabic text has a description; its English text has none.
        await office.PutAsJsonAsync($"{Products}/{id}/translations/ar", new { name = "حقيبة يد", description = "جيبان" }, Cancel);
        await office.PutAsJsonAsync($"{Products}/{id}/translations/en", new { name = "Hand bag" }, Cancel);
        await office.PutAsJsonAsync($"/panel/catalog/fabrics/{canvas}/translations/ar", new { name = "قماش" }, Cancel);
        await office.PutAsJsonAsync($"/panel/catalog/categories/{group}/translations/en", new { name = "Hand bags" }, Cancel);

        var arabic = await ReadAsync($"/store/ar/bags/{number}");
        AssertText(arabic.GetProperty("name"), "حقيبة يد", "ar");
        AssertText(arabic.GetProperty("description"), "جيبان", "ar");
        var pattern = arabic.GetProperty("patterns")[0];
        AssertText(pattern.GetProperty("fabric").GetProperty("name"), "قماش", "ar");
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
        Assert.Equal("fa", Tag(catalog, "groups", await factory.GroupNumberAsync(group)).GetProperty("name").GetProperty("lang").GetString());
        AssertText(Summary(await ReadAsync("/store/fa/catalog"), number).GetProperty("name"), persianName, "fa");
    }

    [Fact]
    public async Task A_size_comes_in_the_asked_language_or_in_persian()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });
        await office.NewBagAsync(id);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var small = (await ReadAsync($"/store/fa/bags/{number}")).GetProperty("sizes")[0].GetProperty("id").GetGuid();

        await office.PutAsJsonAsync($"{Products}/{id}/translations/en", new { sizes = new[] { new { id = small, name = "Small" } } }, Cancel);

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
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف"), categoryId = group });
        var (bag, _) = await office.NewBagAsync(id);
        await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/fabric", new { fabricId = fabric }, Cancel);
        var print = await office.CreatePrintAsync();
        await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/prints", new { printIds = new[] { print } }, Cancel);

        var catalog = await ReadAsync("/store/fa/catalog");

        Assert.DoesNotContain(await factory.GroupNumberAsync(group), Numbers(catalog, "groups"));
        Assert.DoesNotContain(fabric, Ids(catalog, "fabrics"));
        Assert.DoesNotContain(await factory.PrintNumberAsync(print), Numbers(catalog, "prints"));
    }

    [Fact]
    public async Task A_bag_in_an_inactive_group_is_shown_with_no_group()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var group = await office.CreateCategoryAsync();
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف"), categoryId = group });
        await office.NewBagAsync(id);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var groupNumber = await factory.GroupNumberAsync(group);
        Assert.Equal(groupNumber, Summary(await ReadAsync("/store/fa/catalog"), number).GetProperty("groupNumber").GetInt32());

        await office.DeactivateAsync($"/panel/catalog/categories/{group}");

        var catalog = await ReadAsync("/store/fa/catalog");
        Assert.Equal(JsonValueKind.Null, Summary(catalog, number).GetProperty("groupNumber").ValueKind);
        Assert.DoesNotContain(groupNumber, Numbers(catalog, "groups"));
        Assert.Equal(JsonValueKind.Null, (await ReadAsync($"/store/fa/bags/{number}")).GetProperty("group").ValueKind);

        // Back on, it has the number it had, so an address sent before opens it again.
        await office.PostAsync($"/panel/catalog/categories/{group}/activate", null, Cancel);
        Assert.Equal(groupNumber, Summary(await ReadAsync("/store/fa/catalog"), number).GetProperty("groupNumber").GetInt32());
    }

    [Fact]
    public async Task A_group_and_a_print_have_a_number_that_stays_and_a_word_from_their_english_name_in_every_language()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var group = await office.CreateCategoryAsync();
        var print = await office.CreatePrintAsync();
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف"), categoryId = group });
        var (bag, _) = await office.NewBagAsync(id);
        await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/prints", new { printIds = new[] { print } }, Cancel);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);
        var (groupNumber, printNumber) = (await factory.GroupNumberAsync(group), await factory.PrintNumberAsync(print));

        // No English name yet: the number alone.
        await AssertWordsAsync(null, null);

        await office.PutAsJsonAsync($"/panel/catalog/categories/{group}/translations/en", new { name = "Men's Bags" }, Cancel);
        await office.PutAsJsonAsync($"/panel/catalog/prints/{print}/translations/en", new { name = "Tiger & Leopard" }, Cancel);
        await AssertWordsAsync("mens-bags", "tiger-leopard");

        // Another name is another word before the same number, and none is none again.
        await office.PutAsJsonAsync($"/panel/catalog/categories/{group}/translations/en", new { name = "For men" }, Cancel);
        await office.PutAsJsonAsync($"/panel/catalog/prints/{print}/translations/en", new { name = "" }, Cancel);
        await AssertWordsAsync("for-men", null);
        Assert.Equal((groupNumber, printNumber), (await factory.GroupNumberAsync(group), await factory.PrintNumberAsync(print)));

        // The next ones added have the numbers after, and the audit has the number each was given.
        Assert.True(await factory.GroupNumberAsync(await office.CreateCategoryAsync()) > groupNumber);
        Assert.True(await factory.PrintNumberAsync(await office.CreatePrintAsync()) > printNumber);
        Assert.Equal((groupNumber, printNumber), (await AuditedNumberAsync("categories", group), await AuditedNumberAsync("prints", print)));

        async Task<int> AuditedNumberAsync(string entityType, Guid id)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var entityId = id.ToString();
            var made = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.AsNoTracking()
                .SingleAsync(e => e.Action == AuditAction.Created && e.EntityType == entityType && e.EntityId == entityId, Cancel);
            using var changes = JsonDocument.Parse(made.Changes);
            return changes.RootElement.GetProperty("number").GetProperty("new").GetInt32();
        }

        async Task AssertWordsAsync(string? groupWord, string? printWord)
        {
            foreach (var locale in new[] { "fa", "ar", "en" })
            {
                var catalog = await ReadAsync($"/store/{locale}/catalog");
                Assert.Equal(groupWord, Tag(catalog, "groups", groupNumber).GetProperty("word").GetString());
                Assert.Equal(printWord, Tag(catalog, "prints", printNumber).GetProperty("word").GetString());
                var onPage = (await ReadAsync($"/store/{locale}/bags/{number}")).GetProperty("group");
                Assert.Equal((groupNumber, groupWord), (onPage.GetProperty("number").GetInt32(), onPage.GetProperty("word").GetString()));
            }
        }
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
        var (group, print) = (await office.CreateCategoryAsync(), await office.CreatePrintAsync());
        var (id, number) = await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            description = "دو جیب",
            categoryId = group,
            sizes = SmallAndLarge,
        });
        var (bag, _) = await office.NewBagAsync(id);
        await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/fabric", new { fabricId = await office.CreateFabricAsync() }, Cancel);
        await office.PutAsJsonAsync($"{Products}/{id}/patterns/{bag}/prints", new { printIds = new[] { print } }, Cancel);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        // A size with its measures, whose names are then in the answer too (ADR 0081).
        var size = (await ReadAsync($"/store/fa/bags/{number}")).GetProperty("sizes")[0].GetProperty("id").GetGuid();
        await office.PutAsJsonAsync($"{Products}/{id}/sizes/{size}/measures", new { width = 40 }, Cancel);

        var names = PropertyNames(await ReadAsync($"/store/fa/bags/{number}"))
            .Concat(PropertyNames(await ReadAsync("/store/fa/catalog")))
            .ToHashSet();

        // Every name the two answers use, so a new field is a change to this list and to the
        // committed contract (web/store/openapi/store.json), never a quiet addition.
        string[] allowed =
        [
            "number", "word", "name", "description", "group", "groupNumber", "sizes", "patterns", "key", "fabric", "fabricId", "colours",
            "id", "text", "lang", "groups", "fabrics", "bags", "photos", "width", "height", "widths", "price",
            "measures", "depth", "strap", "prints", "printNumbers", "page", "top", "cutting", "sewing", "checking", "photo",
            "notes", "care", "delivery", "returns", "isSoldOut", "post", "freeFrom",
        ];
        Assert.Empty(names.Except(allowed));

        // Neither the model's id nor its bag's, nor its group's or a print's: each is named by its number alone.
        var answers = await _visitor.GetStringAsync($"/store/fa/bags/{number}", Cancel) + await _visitor.GetStringAsync("/store/fa/catalog", Cancel);
        Assert.DoesNotContain(id.ToString(), answers, StringComparison.Ordinal);
        Assert.DoesNotContain(bag.ToString(), answers, StringComparison.Ordinal);
        Assert.DoesNotContain(group.ToString(), answers, StringComparison.Ordinal);
        Assert.DoesNotContain(print.ToString(), answers, StringComparison.Ordinal);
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

    /// <summary>A model with one bag of the store, made by its photo, so the store has something to show.</summary>
    private static async Task<(Guid Id, int Number)> NewModelAsync(HttpClient office)
    {
        var model = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await office.NewBagAsync(model.Id);
        return model;
    }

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

    /// <summary>A group or a print of the catalog's lists, by its number (ADR 0090).</summary>
    private static JsonElement Tag(JsonElement catalog, string list, int number) =>
        catalog.GetProperty(list).EnumerateArray().Single(item => item.GetProperty("number").GetInt32() == number);

    private static List<int> Numbers(JsonElement catalog, string list) =>
        catalog.GetProperty(list).EnumerateArray().Select(item => item.GetProperty("number").GetInt32()).ToList();

    private static List<JsonElement> PatternsOf(JsonElement bag) => bag.GetProperty("patterns").EnumerateArray().ToList();

    private static List<int> PrintsOf(JsonElement pattern) =>
        pattern.GetProperty("printNumbers").EnumerateArray().Select(print => print.GetInt32()).ToList();

    private static List<string> ColoursOf(JsonElement pattern) =>
        pattern.GetProperty("colours").EnumerateArray().Select(colour => colour.GetString()!).ToList();

    private static List<Guid> PhotoIdsOf(JsonElement photos) =>
        photos.EnumerateArray().Select(photo => photo.GetProperty("id").GetGuid()).ToList();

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
}
