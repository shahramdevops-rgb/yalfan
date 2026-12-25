using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Inventory;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Inventory.MaterialApi;

namespace Yalfan.Api.IntegrationTests.Inventory;

/// <summary>The materials the workshop buys and uses up (task 6.1, ADR 0004).</summary>
public sealed class MaterialTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task An_operator_adds_a_material_and_opens_it()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var name = Material.NormalizeName(CatalogApi.UniqueName("آستر"));

        var created = await client.CreateMaterialAsync($"  {name} ", "metre", 12.5m);
        var opened = await (await client.GetAsync($"{Materials}/{created.Id()}", Cancel)).Body();

        Assert.Equal(name, opened.GetProperty("name").GetString());
        Assert.Equal("metre", opened.GetProperty("unit").GetString());
        Assert.Equal(12.5m, opened.GetProperty("lowLevel").GetDecimal());
        Assert.True(opened.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task A_materials_page_changes_its_name_unit_and_low_level()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var id = (await client.CreateMaterialAsync(unit: "metre", lowLevel: 2.5m)).Id();
        var name = Material.NormalizeName(CatalogApi.UniqueName("زیپ"));

        var changed = await client.PutAsJsonAsync($"{Materials}/{id}", new { name, unit = "roll", lowLevel = (decimal?)null }, Cancel);

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var opened = await (await client.GetAsync($"{Materials}/{id}", Cancel)).Body();
        Assert.Equal(name, opened.GetProperty("name").GetString());
        Assert.Equal("roll", opened.GetProperty("unit").GetString());
        Assert.Equal(JsonValueKind.Null, opened.GetProperty("lowLevel").ValueKind);
    }

    [Fact]
    public async Task A_name_is_used_once_and_found_whichever_keyboard_typed_it()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var suffix = CatalogApi.UniqueName(string.Empty).Trim();
        var first = (await client.CreateMaterialAsync($"سگک کمری {Material.NormalizeName(suffix)}")).Id();
        var other = (await client.CreateMaterialAsync()).Id();

        var added = await client.PostAsJsonAsync(Materials, new { name = $"سگك كمري {suffix}", unit = "piece" }, Cancel);
        var renamed = await client.PutAsJsonAsync($"{Materials}/{other}", new { name = $"سگك كمري {suffix}", unit = "piece" }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, added.StatusCode);
        Assert.Equal("inventory.name_taken", await added.ErrorCode());
        Assert.Equal(HttpStatusCode.Conflict, renamed.StatusCode);
        Assert.Equal("inventory.name_taken", await renamed.ErrorCode());
        Assert.Contains(first, (await Search(client, $"?search={Uri.EscapeDataString($"كمري {suffix}")}")).Ids());
    }

    [Theory]
    [InlineData("", "piece", null, "name", "validation.required")]
    [InlineData("سگک", null, null, "unit", "inventory.unit_unknown")]
    [InlineData("سگک", "gallon", "2.5", "unit", "inventory.unit_unknown")]
    [InlineData("سگک", "piece", "2.5", "lowLevel", "quantity.too_precise")]
    [InlineData("سگک", "piece", "0", "lowLevel", "inventory.low_level_out_of_range")]
    [InlineData("سگک", "metre", "1000001", "lowLevel", "inventory.low_level_out_of_range")]
    public async Task What_is_wrong_is_said_beside_its_field(string name, string? unit, string? lowLevel, string field, string code)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var id = (await client.CreateMaterialAsync()).Id();
        var body = new
        {
            name,
            unit,
            lowLevel = lowLevel is null ? (decimal?)null : decimal.Parse(lowLevel, System.Globalization.CultureInfo.InvariantCulture),
        };

        foreach (var response in new[]
        {
            await client.PostAsJsonAsync(Materials, body, Cancel),
            await client.PutAsJsonAsync($"{Materials}/{id}", body, Cancel),
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = Assert.Single((await response.Body()).GetProperty("errors").EnumerateArray());
            Assert.Equal(field, error.GetProperty("field").GetString());
            Assert.Equal(code, error.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task The_list_is_found_by_part_of_the_name_in_persian_alphabetical_order_and_in_pages()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var word = Material.NormalizeName(UniqueWord());
        string[] alphabetical = ["آرم", "پولک", "چسب", "ژلاتین", "گل‌میخ"];
        foreach (var name in alphabetical.Reverse())
        {
            await client.CreateMaterialAsync($"{name} {word}");
        }

        var all = await Search(client, $"?search={Uri.EscapeDataString(word)}");
        var second = await Search(client, $"?search={Uri.EscapeDataString(word)}&page=2&pageSize=3");

        Assert.Equal(alphabetical.Select(name => $"{name} {word}"), Names(all));
        Assert.Equal(alphabetical.Skip(3).Select(name => $"{name} {word}"), Names(second));
        Assert.Equal(5, second.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task A_material_switched_off_leaves_the_list_of_those_in_use_and_keeps_its_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var word = UniqueWord();
        var used = (await client.CreateMaterialAsync($"نخ {word}")).Id();
        var left = (await client.CreateMaterialAsync($"کش {word}")).Id();

        var off = await client.PostAsync($"{Materials}/{left}/deactivate", null, Cancel);

        Assert.False((await off.Body()).GetProperty("isActive").GetBoolean());
        var search = $"?search={Uri.EscapeDataString(word)}";
        Assert.Equal([used], (await Search(client, search + "&isActive=true")).Ids());
        Assert.Equal([left], (await Search(client, search + "&isActive=false")).Ids());
        Assert.Equal(2, (await Search(client, search)).Ids().Count);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(Materials, new { name = $"کش {word}", unit = "metre" }, Cancel)).StatusCode);

        var on = await client.PostAsync($"{Materials}/{left}/activate", null, Cancel);
        Assert.True((await on.Body()).GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task A_missing_material_is_not_found()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var missing = $"{Materials}/{Guid.CreateVersion7()}";

        foreach (var response in new[]
        {
            await client.GetAsync(missing, Cancel),
            await client.PutAsJsonAsync(missing, new { name = "سگک", unit = "piece" }, Cancel),
            await client.PostAsync($"{missing}/deactivate", null, Cancel),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("inventory.material_not_found", await response.ErrorCode());
        }
    }

    [Theory]
    [InlineData(Role.Owner)]
    [InlineData(Role.Manager)]
    [InlineData(Role.Operator)]
    public async Task Every_staff_role_adds_materials(Role role)
    {
        using var client = await factory.CreateClientAsAsync(role);

        await client.CreateMaterialAsync();
    }

    [Fact]
    public async Task An_anonymous_caller_reads_no_materials()
    {
        using var client = factory.CreateBrowserClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Materials, Cancel)).StatusCode);
    }

    [Fact]
    public async Task A_change_is_audited_with_the_unit_as_its_code()
    {
        using var client = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var created = await client.CreateMaterialAsync(unit: "metre");
        var id = created.Id();

        await client.PutAsJsonAsync(
            $"{Materials}/{id}", new { name = created.GetProperty("name").GetString(), unit = "roll", lowLevel = 1.5m }, Cancel);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var materialId = id.ToString();
        var entry = Assert.Single(await db.AuditEntries.AsNoTracking()
            .Where(e => e.EntityType == "materials" && e.EntityId == materialId && e.Action == AuditAction.Updated)
            .ToListAsync(Cancel));

        Assert.Equal(session.User.Id, entry.UserId);
        using var changes = JsonDocument.Parse(entry.Changes);
        Assert.Equal("metre", changes.RootElement.GetProperty("unit").GetProperty("old").GetString());
        Assert.Equal("roll", changes.RootElement.GetProperty("unit").GetProperty("new").GetString());
        Assert.Equal(1.5m, changes.RootElement.GetProperty("lowLevel").GetProperty("new").GetDecimal());
        Assert.False(changes.RootElement.TryGetProperty("name", out _));
    }

    /// <summary>A word no other material's name contains, ending in a letter (see the contractor search tests).</summary>
    private static string UniqueWord() => CatalogApi.UniqueName("آزمون").Replace(" ", "ـ", StringComparison.Ordinal) + "ـ";

    private static IEnumerable<string?> Names(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString());

    private static async Task<JsonElement> Search(HttpClient client, string queryString)
    {
        var response = await client.GetAsync(Materials + queryString, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }
}
