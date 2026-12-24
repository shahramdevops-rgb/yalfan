using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// How large a bag is (task 11.5b, ADR 0081): typed in the panel for each size, or for a model that has
/// none, and shown by the store in every language.
/// </summary>
public sealed class BagMeasuresTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Products = "/panel/catalog/products";

    private static readonly string[] SmallAndLarge = ["کوچک", "بزرگ"];
    private static readonly string[] Locales = ["fa", "ar", "en"];

    private readonly HttpClient _visitor = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    private sealed record Measures(int? Width, int? Height, int? Depth, int? Strap);

    private static readonly Measures None = new(null, null, null, null);

    [Fact]
    public async Task Every_staff_role_measures_a_model_without_sizes_and_an_empty_one_takes_it_off()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        Assert.Equal(None, Of(await ModelAsync(office, id)));

        foreach (var (role, measures) in new[]
        {
            (Role.Operator, new Measures(40, 32, 12, 110)),
            (Role.Manager, new Measures(41, 32, null, null)),
            (Role.Owner, None),
        })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var saved = await PutAsync(staff, id, sizeId: null, measures);

            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            Assert.Equal(measures, Of(await saved.Body()));
            Assert.Equal(measures, Of(await ModelAsync(staff, id)));
        }
    }

    [Fact]
    public async Task A_model_with_sizes_is_measured_size_by_size()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });
        var sizes = SizeIds(await ModelAsync(office, id));

        await PutAsync(office, id, sizes[1], new Measures(40, 32, 12, null));

        var model = await ModelAsync(office, id);
        Assert.Equal([None, new Measures(40, 32, 12, null)], model.GetProperty("sizes").EnumerateArray().Select(Of));
        Assert.Equal(None, Of(model));

        // A page opened before the first size was added still sends the model's own.
        var stale = await PutAsync(office, id, sizeId: null, new Measures(50, null, null, null));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("catalog.measures_of_each_size", await stale.ErrorCode());

        // Another model's size is none of this one's.
        var (other, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });
        var crossed = await PutAsync(office, other, sizes[0], new Measures(50, null, null, null));
        Assert.Equal(HttpStatusCode.NotFound, crossed.StatusCode);
        Assert.Equal("catalog.size_not_found", await crossed.ErrorCode());
        Assert.Equal(None, Of((await ModelAsync(office, id)).GetProperty("sizes")[0]));
    }

    [Fact]
    public async Task The_first_size_added_to_a_measured_model_takes_its_measures()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await PutAsync(office, id, sizeId: null, new Measures(40, 32, 12, 110));

        await office.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "کوچک" }, Cancel);
        await office.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "بزرگ" }, Cancel);

        var model = await ModelAsync(office, id);
        Assert.Equal(None, Of(model));
        Assert.Equal([new Measures(40, 32, 12, 110), None], model.GetProperty("sizes").EnumerateArray().Select(Of));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(BagMeasures.MaxCentimetres + 1)]
    public async Task A_measure_that_cannot_be_is_refused_at_its_field(int wrong)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });

        foreach (var (field, measures) in new[]
        {
            ("width", new Measures(wrong, 32, 12, 110)),
            ("height", new Measures(40, wrong, 12, 110)),
            ("depth", new Measures(40, 32, wrong, 110)),
            ("strap", new Measures(40, 32, 12, wrong)),
        })
        {
            var refused = await PutAsync(office, id, sizeId: null, measures);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal("catalog.measure_out_of_range", await refused.FieldCodeAsync(field));
        }

        Assert.Equal(None, Of(await ModelAsync(office, id)));
    }

    [Fact]
    public async Task Only_staff_measure_a_bag_and_only_a_models()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });
        var size = SizeIds(await ModelAsync(office, id))[0];
        using var contractor = await factory.NewAppContractorAsync(office);

        foreach (var sizeId in new Guid?[] { null, size })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await PutAsync(contractor.App, id, sizeId, None)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await PutAsync(_visitor, id, sizeId, None)).StatusCode);

            var missing = await PutAsync(office, Guid.CreateVersion7(), sizeId, None);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal("catalog.product_not_found", await missing.ErrorCode());
        }
    }

    [Fact]
    public async Task The_store_tells_a_bags_measures_in_every_language_and_nothing_until_one_is_typed()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await office.NewBagAsync(id);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        Assert.All(await BagInEveryLanguageAsync(number), bag => Assert.Equal(JsonValueKind.Null, bag.GetProperty("measures").ValueKind));

        await PutAsync(office, id, sizeId: null, new Measures(40, null, null, 110));
        Assert.All(await BagInEveryLanguageAsync(number), bag => Assert.Equal(new Measures(40, null, null, 110), Of(bag)));

        // Once it has sizes, each says its own and the bag itself nothing.
        await office.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "کوچک" }, Cancel);
        await office.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "بزرگ" }, Cancel);
        Assert.All(await BagInEveryLanguageAsync(number), bag =>
        {
            Assert.Equal(JsonValueKind.Null, bag.GetProperty("measures").ValueKind);
            var sizes = bag.GetProperty("sizes");
            Assert.Equal(new Measures(40, null, null, 110), Of(sizes[0]));
            Assert.Equal(JsonValueKind.Null, sizes[1].GetProperty("measures").ValueKind);
        });
    }

    [Fact]
    public async Task The_store_tells_the_sizes_measures_alone_even_if_the_model_was_left_its_own()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });
        await office.NewBagAsync(id);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        // What a save that read the model just before its first size was added leaves behind it (ADR 0081 point 9).
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand("update products set width_cm = 40 where id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Cancel));

        Assert.All(await BagInEveryLanguageAsync(number), bag => Assert.Equal(JsonValueKind.Null, bag.GetProperty("measures").ValueKind));
    }

    [Theory]
    [InlineData("products", "width_cm = 0")]
    [InlineData("products", "strap_cm = 301")]
    [InlineData("product_sizes", "height_cm = -1")]
    [InlineData("product_sizes", "width_cm = 40, depth_cm = 301")]
    public async Task The_database_keeps_each_measure_in_its_range(string table, string change)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = SmallAndLarge });

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        var key = table == "products" ? "id" : "product_id";
        await using var command = new NpgsqlCommand($"update {table} set {change} where {key} = @id", connection);
        command.Parameters.AddWithValue("id", id);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
        Assert.Equal($"ck_{table}_measures", refused.ConstraintName);
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, Guid id, Guid? sizeId, Measures measures) =>
        client.PutAsJsonAsync(sizeId is null ? $"{Products}/{id}/measures" : $"{Products}/{id}/sizes/{sizeId}/measures", measures, Cancel);

    private static async Task<JsonElement> ModelAsync(HttpClient client, Guid id) => await (await client.GetAsync($"{Products}/{id}", Cancel)).Body();

    private async Task<IReadOnlyList<JsonElement>> BagInEveryLanguageAsync(int number)
    {
        var bags = new List<JsonElement>();
        foreach (var locale in Locales)
        {
            bags.Add(await (await _visitor.GetAsync($"/store/{locale}/bags/{number}", Cancel)).Body());
        }

        return bags;
    }

    private static List<Guid> SizeIds(JsonElement model) =>
        model.GetProperty("sizes").EnumerateArray().Select(size => size.GetProperty("id").GetGuid()).ToList();

    /// <summary>The measures a model, a size or a bag of the store was answered with.</summary>
    private static Measures Of(JsonElement measured)
    {
        var measures = measured.GetProperty("measures");
        int? Read(string name) => measures.GetProperty(name) is { ValueKind: JsonValueKind.Number } value ? value.GetInt32() : null;
        return new Measures(Read("width"), Read("height"), Read("depth"), Read("strap"));
    }
}
