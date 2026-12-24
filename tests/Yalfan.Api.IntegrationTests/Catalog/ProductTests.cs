using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

public sealed class ProductTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string[] ThreeSizes = ["کوچک", "متوسط", "بزرگ"];
    private static readonly string[] SmallAndNone = ["کوچک", " "];

    [Fact]
    public async Task A_model_is_its_name_its_sizes_and_nothing_of_a_fabric_or_colour()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var category = await client.CreateCategoryAsync();
        var name = CatalogApi.UniqueName("کوله مدرسه");

        var (id, number) = await client.CreateProductAsync(new
        {
            name,
            description = "دسته‌ی چرمی",
            categoryId = category,
            sizes = ThreeSizes,
        });

        var product = await (await client.GetAsync($"/panel/catalog/products/{id}", Cancel)).Body();
        Assert.Equal(number, product.GetProperty("number").GetInt32());
        Assert.Equal(name, product.GetProperty("name").GetString());
        Assert.Equal("دسته‌ی چرمی", product.GetProperty("description").GetString());
        Assert.Equal(category, product.GetProperty("category").GetProperty("id").GetGuid());
        Assert.True(product.GetProperty("isActive").GetBoolean());
        Assert.Equal(ThreeSizes, product.GetProperty("sizes").EnumerateArray().Select(s => s.GetProperty("name").GetString()));

        // Production asks for neither, and the store's bags come from their photos (ADR 0082).
        Assert.DoesNotContain(product.EnumerateObject(), property => property.Name is "variants" or "fabrics" or "colours");
    }

    /// <summary>All a new model needs to be ordered (ADR 0080): a name.</summary>
    [Fact]
    public async Task A_model_is_created_with_its_name_alone()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف دوشی") });

        var product = await (await client.GetAsync($"/panel/catalog/products/{id}", Cancel)).Body();
        Assert.Empty(product.GetProperty("sizes").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, product.GetProperty("category").ValueKind);
    }

    [Fact]
    public async Task Models_are_numbered_one_after_another_from_101()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var first = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        var second = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });

        Assert.True(first.Number >= 101);
        Assert.Equal(first.Number + 1, second.Number);
    }

    [Fact]
    public async Task A_model_name_is_used_once_even_when_typed_on_an_arabic_keyboard()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var suffix = CatalogApi.UniqueName(string.Empty).Trim();
        await client.CreateProductAsync(new { name = $"کیف کمری {suffix}" });

        var response = await client.PostAsJsonAsync("/panel/catalog/products", new { name = $"كيف  كمری {suffix}" }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("catalog.name_taken", await response.ErrorCode());
    }

    [Fact]
    public async Task A_missing_category_or_model_is_not_found()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var missing = Guid.CreateVersion7();

        var created = await client.PostAsJsonAsync(
            "/panel/catalog/products", new { name = CatalogApi.UniqueName("کیف"), categoryId = missing }, Cancel);
        var get = await client.GetAsync($"/panel/catalog/products/{missing}", Cancel);

        Assert.Equal("catalog.category_not_found", await created.ErrorCode());
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal("catalog.product_not_found", await get.ErrorCode());
    }

    [Fact]
    public async Task An_empty_size_name_is_a_validation_error_on_that_size()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var response = await client.PostAsJsonAsync(
            "/panel/catalog/products", new { name = CatalogApi.UniqueName("کیف"), sizes = SmallAndNone }, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single((await response.Body()).GetProperty("errors").EnumerateArray());
        Assert.Equal("sizes[1]", error.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Creating_a_model_is_audited_with_its_persian_name()
    {
        using var client = factory.CreateBrowserClient();
        var operatorSession = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var name = CatalogApi.UniqueName("کیف");

        var (id, number) = await client.CreateProductAsync(new { name });

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var productId = id.ToString();
        var translationId = $"{id},fa";
        var entries = await db.AuditEntries.AsNoTracking()
            .Where(e => (e.EntityType == "products" && e.EntityId == productId)
                || (e.EntityType == "product_translations" && e.EntityId == translationId))
            .ToListAsync(Cancel);

        Assert.Equal(2, entries.Count);
        Assert.All(entries, e =>
        {
            Assert.Equal(AuditAction.Created, e.Action);
            Assert.Equal(operatorSession.User.Id, e.UserId);
        });
        var product = Changes(entries.Single(e => e.EntityType == "products"));
        Assert.Equal(number, product.GetProperty("number").GetProperty("new").GetInt32());
        var translation = Changes(entries.Single(e => e.EntityType == "product_translations"));
        Assert.Equal(name, translation.GetProperty("name").GetProperty("new").GetString());
    }

    private static JsonElement Changes(AuditEntry entry)
    {
        using var document = JsonDocument.Parse(entry.Changes);
        return document.RootElement.Clone();
    }
}
