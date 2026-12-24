using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// Changing a model from its page (task 1.6.2, ADR 0023): its name, description and category,
/// its switch, and its sizes. Each test changes only models it
/// made itself, because the tests of a class share one database.
/// </summary>
public sealed class ProductEditTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Products = "/panel/catalog/products";

    private static readonly string[] Small = ["کوچک"];
    private static readonly string[] ThreeSizesOutOfOrder = ["کوچک", "بزرگ", "متوسط"];

    [Fact]
    public async Task A_model_is_renamed_described_and_moved_to_another_category_and_keeps_its_number()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await client.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            description = "قدیمی",
            categoryId = await client.CreateCategoryAsync(),
        });
        var category = await client.CreateCategoryAsync();
        var name = CatalogApi.UniqueName("کیف کمری");

        var saved = await client.PutAsJsonAsync($"{Products}/{id}", new { name, description = "دو جیب", categoryId = category }, Cancel);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var product = await (await client.GetAsync($"{Products}/{id}", Cancel)).Body();
        Assert.Equal(number, product.GetProperty("number").GetInt32());
        Assert.Equal(name, product.GetProperty("name").GetString());
        Assert.Equal("دو جیب", product.GetProperty("description").GetString());
        Assert.Equal(category, product.GetProperty("category").GetProperty("id").GetGuid());
        Assert.True(product.GetProperty("category").GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task A_model_cannot_take_another_models_name_but_may_keep_its_own()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var suffix = CatalogApi.UniqueName(string.Empty).Trim();
        await client.CreateProductAsync(new { name = $"کیف کمری {suffix}" });
        var (other, _) = await client.CreateProductAsync(new { name = $"کیف دوشی {suffix}" });

        var taken = await client.PutAsJsonAsync($"{Products}/{other}", new { name = $"كيف  كمری {suffix}" }, Cancel);
        var own = await client.PutAsJsonAsync($"{Products}/{other}", new { name = $"کیف دوشی {suffix}", description = "تازه" }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("catalog.name_taken", await taken.ErrorCode());
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal("تازه", (await own.Body()).GetProperty("description").GetString());
    }

    [Fact]
    public async Task A_kept_inactive_category_saves_but_a_newly_chosen_one_is_refused()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var category = await client.CreateCategoryAsync();
        var name = CatalogApi.UniqueName("کوله");
        var (id, _) = await client.CreateProductAsync(new { name, categoryId = category });
        var otherCategory = await client.CreateCategoryAsync();
        await client.DeactivateAsync($"/panel/catalog/categories/{category}");
        await client.DeactivateAsync($"/panel/catalog/categories/{otherCategory}");

        var kept = await client.PutAsJsonAsync($"{Products}/{id}", new { name, description = "تازه", categoryId = category }, Cancel);
        var chosen = await client.PutAsJsonAsync($"{Products}/{id}", new { name, categoryId = otherCategory }, Cancel);
        var missing = await client.PutAsJsonAsync($"{Products}/{id}", new { name, categoryId = Guid.CreateVersion7() }, Cancel);

        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        Assert.False((await kept.Body()).GetProperty("category").GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, chosen.StatusCode);
        Assert.Equal("catalog.category_inactive", await chosen.ErrorCode());
        Assert.Equal("catalog.category_not_found", await missing.ErrorCode());
    }

    [Fact]
    public async Task A_deactivated_model_takes_no_new_size_or_rate_until_it_is_activated()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف پول") });
        var body = await client.AddOutsidePartAsync(id, "تنه");

        var deactivated = await client.PostAsync($"{Products}/{id}/deactivate", null, Cancel);
        var size = await client.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "بزرگ" }, Cancel);
        var rate = await client.PostAsJsonAsync(
            "/panel/production/rates", new { productId = id, partId = body, amount = 500_000, startsOn = "2026-12-01" }, Cancel);

        Assert.False((await deactivated.Body()).GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, size.StatusCode);
        Assert.Equal("catalog.product_inactive", await size.ErrorCode());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rate.StatusCode);
        Assert.Equal("production.product_inactive", await rate.ErrorCode());

        var activated = await client.PostAsync($"{Products}/{id}/activate", null, Cancel);
        Assert.True((await activated.Body()).GetProperty("isActive").GetBoolean());
        var added = await client.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "بزرگ" }, Cancel);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
    }

    [Fact]
    public async Task A_model_takes_its_first_size_and_a_further_one_at_the_end()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });

        var first = await client.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "متوسط" }, Cancel);
        var second = await client.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "بزرگ" }, Cancel);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var product = await (await client.GetAsync($"{Products}/{id}", Cancel)).Body();
        Assert.Equal(["متوسط", "بزرگ"], product.GetProperty("sizes").EnumerateArray().Select(s => s.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Sizes_are_renamed_and_dragged_into_a_new_order()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = ThreeSizesOutOfOrder });
        var (other, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = Small });
        var sizes = (await (await client.GetAsync($"{Products}/{id}", Cancel)).Body()).GetProperty("sizes").EnumerateArray().Select(s => s.Id()).ToList();
        var otherSize = Assert.Single((await (await client.GetAsync($"{Products}/{other}", Cancel)).Body()).GetProperty("sizes").EnumerateArray()).Id();

        // A swap of two neighbours: it would fail half way with a unique index on the position.
        var reordered = await client.PutAsJsonAsync($"{Products}/{id}/sizes/order", new { sizeIds = new[] { sizes[0], sizes[2], sizes[1] } }, Cancel);
        var renamed = await client.PutAsJsonAsync($"{Products}/{id}/sizes/{sizes[0]}", new { name = "کوچک‌تر" }, Cancel);
        var duplicate = await client.PutAsJsonAsync($"{Products}/{id}/sizes/{sizes[0]}", new { name = "بزرگ" }, Cancel);
        var outdated = await client.PutAsJsonAsync($"{Products}/{id}/sizes/order", new { sizeIds = new[] { sizes[1], sizes[0] } }, Cancel);
        var wrongModel = await client.PutAsJsonAsync($"{Products}/{id}/sizes/{otherSize}", new { name = "خرد" }, Cancel);

        Assert.Equal(HttpStatusCode.OK, reordered.StatusCode);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(
            ["کوچک‌تر", "متوسط", "بزرگ"],
            (await renamed.Body()).GetProperty("sizes").EnumerateArray().Select(s => s.GetProperty("name").GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal("catalog.size_name_duplicate", await duplicate.ErrorCode());
        Assert.Equal(HttpStatusCode.Conflict, outdated.StatusCode);
        Assert.Equal("catalog.size_order_outdated", await outdated.ErrorCode());
        Assert.Equal(HttpStatusCode.NotFound, wrongModel.StatusCode);
        Assert.Equal("catalog.size_not_found", await wrongModel.ErrorCode());
    }

    [Fact]
    public async Task A_renamed_model_is_audited_with_its_old_and_new_name()
    {
        using var client = factory.CreateBrowserClient();
        var operatorSession = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var oldName = CatalogApi.UniqueName("کیف");
        var newName = CatalogApi.UniqueName("کیف");
        var (id, _) = await client.CreateProductAsync(new { name = oldName });

        await client.PutAsJsonAsync($"{Products}/{id}", new { name = newName }, Cancel);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var translationId = $"{id},fa";
        var update = await db.AuditEntries.AsNoTracking().SingleAsync(
            e => e.Action == AuditAction.Updated && e.UserId == operatorSession.User.Id
                && e.EntityType == "product_translations" && e.EntityId == translationId,
            Cancel);

        var name = Changes(update).GetProperty("name");
        Assert.Equal(oldName, name.GetProperty("old").GetString());
        Assert.Equal(newName, name.GetProperty("new").GetString());
    }

    [Fact]
    public async Task An_anonymous_caller_cannot_change_a_model()
    {
        using var operatorClient = await factory.CreateClientAsAsync(Role.Operator);
        var name = CatalogApi.UniqueName("کیف");
        var (id, _) = await operatorClient.CreateProductAsync(new { name });
        using var anonymous = factory.CreateBrowserClient();

        var renamed = await anonymous.PutAsJsonAsync($"{Products}/{id}", new { name = CatalogApi.UniqueName("کیف") }, Cancel);
        var deactivated = await anonymous.PostAsync($"{Products}/{id}/deactivate", null, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deactivated.StatusCode);
        var product = await (await operatorClient.GetAsync($"{Products}/{id}", Cancel)).Body();
        Assert.Equal(name, product.GetProperty("name").GetString());
        Assert.True(product.GetProperty("isActive").GetBoolean());
    }

    private static JsonElement Changes(AuditEntry entry)
    {
        using var document = JsonDocument.Parse(entry.Changes);
        return document.RootElement.Clone();
    }
}
