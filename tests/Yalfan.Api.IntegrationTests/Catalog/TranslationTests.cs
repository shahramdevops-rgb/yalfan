using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// The catalog's texts in Arabic and English (task 11.5c, ADR 0084): typed in the panel, shown on the store's
/// pages in that language, the Persian showing until they are and again once they are taken off.
/// </summary>
public sealed class TranslationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Catalog = "/panel/catalog";
    private const string Products = "/panel/catalog/products";

    private static readonly string[] SmallAndLarge = ["کوچک", "بزرگ"];

    private readonly HttpClient _visitor = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task A_name_typed_in_english_stands_on_the_stores_english_page_until_it_is_taken_off()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var persian = CatalogApi.UniqueName("کوله شهری");
        var english = CatalogApi.UniqueName("City Backpack");
        var (id, number) = await office.CreateProductAsync(new { name = persian, description = "کوله سبک" });
        await office.NewBagAsync(id);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        var saved = await PutAsync(office, $"{Products}/{id}", "en", new { name = $"  {english} ", description = "Light.\nTwo pockets." });

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var model = await saved.Body();
        Assert.Equal(persian, model.GetProperty("name").GetString());
        Assert.Equal(english, model.GetProperty("translations").GetProperty("en").GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, model.GetProperty("translations").GetProperty("ar").ValueKind);

        var page = await BagAsync("en", number);
        AssertText(page.GetProperty("name"), english, "en");
        AssertText(page.GetProperty("description"), "Light.\nTwo pockets.", "en");
        AssertText((await BagAsync("ar", number)).GetProperty("name"), persian, "fa");
        AssertText((await BagAsync("fa", number)).GetProperty("name"), persian, "fa");

        // The Persian name corrected leaves the English one, which nothing says is wrong now.
        await office.PutAsJsonAsync($"{Products}/{id}", new { name = $"{persian} نو", description = "کوله سبک" }, Cancel);
        AssertText((await BagAsync("en", number)).GetProperty("name"), english, "en");

        await PutAsync(office, $"{Products}/{id}", "en", new { name = "", description = "" });
        AssertText((await BagAsync("en", number)).GetProperty("name"), $"{persian} نو", "fa");
        AssertText((await BagAsync("en", number)).GetProperty("description"), "کوله سبک", "fa");
    }

    [Fact]
    public async Task The_sizes_are_named_with_their_model_and_offered_on_the_next()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });
        var sizes = SizeIds(await ModelAsync(office, id));
        var small = new { id = sizes[0], name = "Small" };

        await PutAsync(office, $"{Products}/{id}", "en", new { sizes = new[] { small, new { id = sizes[1], name = "Large" } } });

        // Left out, a size keeps its name: it may have come while the page was open.
        var model = await (await PutAsync(office, $"{Products}/{id}", "en", new { sizes = new[] { small } })).Body();
        Assert.Equal(["Small", "Large"], model.GetProperty("sizes").EnumerateArray().Select(size => EnglishOf(size)));

        // The newest model's word is the one offered.
        var (next, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });
        var nextLarge = SizeIds(await ModelAsync(office, next))[1];
        await PutAsync(office, $"{Products}/{next}", "en", new { sizes = new[] { new { id = nextLarge, name = "Big" } } });

        var offers = await (await office.GetAsync($"{Catalog}/size-translations/en", Cancel)).Body();
        Assert.Equal(
            [("بزرگ", "Big"), ("کوچک", "Small")],
            offers.EnumerateArray().Select(offer => (offer.GetProperty("name").GetString(), offer.GetProperty("translation").GetString())));
        Assert.Empty((await (await office.GetAsync($"{Catalog}/size-translations/ar", Cancel)).Body()).EnumerateArray());

        // Another model's size is none of this one's.
        var crossed = await PutAsync(office, $"{Products}/{id}", "en", new { sizes = new[] { new { id = nextLarge, name = "Huge" } } });
        Assert.Equal(HttpStatusCode.NotFound, crossed.StatusCode);
        Assert.Equal("catalog.size_not_found", await crossed.ErrorCode());
    }

    [Theory]
    [InlineData("fabrics")]
    [InlineData("prints")]
    [InlineData("categories")]
    public async Task A_fabric_print_or_category_is_named_in_its_list_and_unnamed_when_emptied(string kind)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var persian = CatalogApi.UniqueName("برزنت");
        var id = kind switch
        {
            "fabrics" => await office.CreateFabricAsync(persian),
            "prints" => await office.CreatePrintAsync(persian),
            _ => await office.CreateCategoryAsync(persian),
        };
        var english = CatalogApi.UniqueName("Canvas");

        await PutAsync(office, $"{Catalog}/{kind}/{id}", "en", new { name = english });
        await PutAsync(office, $"{Catalog}/{kind}/{id}", "ar", new { name = "قماش" });

        var item = await ItemAsync(office, kind, id);
        Assert.Equal(persian, item.GetProperty("name").GetString());
        Assert.Equal((english, "قماش"), (EnglishOf(item), item.GetProperty("translations").GetProperty("ar").GetString()));

        await PutAsync(office, $"{Catalog}/{kind}/{id}", "en", new { name = " " });
        Assert.Null(EnglishOf(await ItemAsync(office, kind, id)));
        Assert.Equal("قماش", (await ItemAsync(office, kind, id)).GetProperty("translations").GetProperty("ar").GetString());
    }

    [Theory]
    [InlineData("products")]
    [InlineData("fabrics")]
    [InlineData("prints")]
    [InlineData("categories")]
    public async Task A_name_another_has_in_the_language_is_refused_whatever_its_capitals(string kind)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var name = CatalogApi.UniqueName("Tote");
        var first = await NewAsync(office, kind);
        var second = await NewAsync(office, kind);
        await PutAsync(office, $"{Catalog}/{kind}/{first}", "en", new { name });

        foreach (var same in new[] { name, name.ToUpperInvariant() })
        {
            var refused = await PutAsync(office, $"{Catalog}/{kind}/{second}", "en", new { name = same });
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("catalog.name_taken", await refused.ErrorCode());
        }

        // Its own name again, in other capitals, and the same word in the other language are both its to have.
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(office, $"{Catalog}/{kind}/{first}", "en", new { name = name.ToUpperInvariant() })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(office, $"{Catalog}/{kind}/{second}", "ar", new { name })).StatusCode);
    }

    [Fact]
    public async Task What_cannot_stand_on_the_page_is_refused_at_its_field()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });
        var sizes = SizeIds(await ModelAsync(office, id));
        var tooLong = new string('a', Product.NameMaxLength + 1);

        foreach (var (field, code, body) in new (string, string, object)[]
        {
            ("name", "catalog.name_required", new { description = "Light." }),
            ("name", "catalog.name_too_long", new { name = tooLong }),
            ("name", "catalog.text_not_english", new { name = "کوله" }),
            ("description", "catalog.text_not_english", new { name = "Backpack", description = "سبک" }),
            ("description", "catalog.description_too_long", new { name = "Backpack", description = new string('a', Product.DescriptionMaxLength + 1) }),
            ("sizes[1].name", "catalog.text_not_english", new { sizes = new[] { new { id = sizes[0], name = "Small" }, new { id = sizes[1], name = "بزرگ" } } }),
            ("sizes[0].name", "catalog.name_too_long", new { sizes = new[] { new { id = sizes[0], name = tooLong } } }),
        })
        {
            var refused = await PutAsync(office, $"{Products}/{id}", "en", body);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(code, await refused.FieldCodeAsync(field));
        }

        // Never a server's error, whatever is sent for the sizes.
        foreach (var body in new object[]
        {
            new { sizes = new object?[] { null } },
            new { sizes = new[] { new { id = sizes[0], name = "S" }, new { id = sizes[0], name = "M" } } },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(office, $"{Products}/{id}", "en", body)).StatusCode);
        }

        var same = await PutAsync(office, $"{Products}/{id}", "en", new { sizes = sizes.Select(size => new { id = size, name = "One" }) });
        Assert.Equal("catalog.size_name_duplicate", await same.ErrorCode());
        Assert.All((await ModelAsync(office, id)).GetProperty("sizes").EnumerateArray(), size => Assert.Null(EnglishOf(size)));

        var fabric = await office.CreateFabricAsync();
        var persian = await PutAsync(office, $"{Catalog}/fabrics/{fabric}", "en", new { name = "برزنت" });
        Assert.Equal("catalog.text_not_english", await persian.ErrorCode());
    }

    [Fact]
    public async Task Only_staff_type_a_text_only_in_arabic_or_english_and_only_of_what_there_is()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        using var contractor = await factory.NewAppContractorAsync(office);

        foreach (var kind in new[] { "products", "fabrics", "prints", "categories" })
        {
            var path = $"{Catalog}/{kind}/{await NewAsync(office, kind)}";
            foreach (var role in new[] { Role.Operator, Role.Manager, Role.Owner })
            {
                using var staff = await factory.CreateClientAsAsync(role);
                Assert.Equal(HttpStatusCode.OK, (await PutAsync(staff, path, "en", new { name = CatalogApi.UniqueName("Bag") })).StatusCode);
            }

            Assert.Equal(HttpStatusCode.Forbidden, (await PutAsync(contractor.App, path, "en", new { name = "Bag" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await PutAsync(_visitor, path, "en", new { name = "Bag" })).StatusCode);

            // The Persian name has a route of its own.
            foreach (var locale in new[] { "fa", "de", "EN" })
            {
                var unknown = await PutAsync(office, path, locale, new { name = "Bag" });
                Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
                Assert.Equal("store.locale_unknown", await unknown.ErrorCode());
            }

            var missing = await PutAsync(office, $"{Catalog}/{kind}/{Guid.CreateVersion7()}", "en", new { name = "Bag" });
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await contractor.App.GetAsync($"{Catalog}/size-translations/en", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await office.GetAsync($"{Catalog}/size-translations/fa", Cancel)).StatusCode);
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string item, string locale, object body) =>
        client.PutAsJsonAsync($"{item}/translations/{locale}", body, Cancel);

    private static async Task<Guid> NewAsync(HttpClient client, string kind) => kind switch
    {
        "products" => (await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") })).Id,
        "fabrics" => await client.CreateFabricAsync(),
        "prints" => await client.CreatePrintAsync(),
        _ => await client.CreateCategoryAsync(),
    };

    private static async Task<JsonElement> ModelAsync(HttpClient client, Guid id) => await (await client.GetAsync($"{Products}/{id}", Cancel)).Body();

    private static async Task<JsonElement> ItemAsync(HttpClient client, string kind, Guid id) =>
        (await (await client.GetAsync($"{Catalog}/{kind}", Cancel)).Body()).EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == id);

    private async Task<JsonElement> BagAsync(string locale, int number) =>
        await (await _visitor.GetAsync($"/store/{locale}/bags/{number}", Cancel)).Body();

    private static List<Guid> SizeIds(JsonElement model) =>
        model.GetProperty("sizes").EnumerateArray().Select(size => size.GetProperty("id").GetGuid()).ToList();

    private static string? EnglishOf(JsonElement named) => named.GetProperty("translations").GetProperty("en").GetString();

    private static void AssertText(JsonElement text, string expected, string lang)
    {
        Assert.Equal(expected, text.GetProperty("text").GetString());
        Assert.Equal(lang, text.GetProperty("lang").GetString());
    }
}
