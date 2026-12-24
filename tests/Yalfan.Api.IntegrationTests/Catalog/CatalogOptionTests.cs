using System.Net;
using System.Net.Http.Json;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>Categories, fabrics and prints: the lists a model's group and the store's bags are picked from.</summary>
public sealed class CatalogOptionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("categories")]
    [InlineData("fabrics")]
    [InlineData("prints")]
    public async Task An_operator_adds_renames_and_lists_an_option(string kind)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var name = CatalogApi.UniqueName("گزینه");
        var newName = CatalogApi.UniqueName("گزینه");

        var created = await client.PostAsJsonAsync($"/panel/catalog/{kind}", new { name = $"  {name} " }, Cancel);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Body()).GetProperty("id").GetGuid();
        Assert.Equal(name, (await created.Body()).GetProperty("name").GetString());

        var renamed = await client.PutAsJsonAsync($"/panel/catalog/{kind}/{id}", new { name = newName }, Cancel);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);

        var list = await (await client.GetAsync($"/panel/catalog/{kind}", Cancel)).Body();
        var listed = Assert.Single(list.EnumerateArray(), item => item.GetProperty("id").GetGuid() == id);
        Assert.Equal(newName, listed.GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("fabrics")]
    [InlineData("prints")]
    public async Task A_name_is_used_once_even_when_typed_on_an_arabic_keyboard(string kind)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var suffix = CatalogApi.UniqueName(string.Empty).Trim();
        Assert.True((await client.PostAsJsonAsync($"/panel/catalog/{kind}", new { name = $"مشمع کوبیده {suffix}" }, Cancel)).IsSuccessStatusCode);

        var response = await client.PostAsJsonAsync($"/panel/catalog/{kind}", new { name = $"مشمع كوبيده {suffix}" }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("catalog.name_taken", await response.ErrorCode());
    }

    [Theory]
    [InlineData("fabrics")]
    [InlineData("prints")]
    public async Task A_rename_to_another_options_name_is_refused_but_keeping_the_own_name_is_not(string kind)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var taken = CatalogApi.UniqueName("چرم");
        var own = CatalogApi.UniqueName("چرم");
        await client.PostAsJsonAsync($"/panel/catalog/{kind}", new { name = taken }, Cancel);
        var id = (await (await client.PostAsJsonAsync($"/panel/catalog/{kind}", new { name = own }, Cancel)).Body()).GetProperty("id").GetGuid();

        var toTaken = await client.PutAsJsonAsync($"/panel/catalog/{kind}/{id}", new { name = taken }, Cancel);
        var toOwn = await client.PutAsJsonAsync($"/panel/catalog/{kind}/{id}", new { name = own }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, toTaken.StatusCode);
        Assert.Equal("catalog.name_taken", await toTaken.ErrorCode());
        Assert.Equal(HttpStatusCode.OK, toOwn.StatusCode);
    }

    [Theory]
    [InlineData("fabrics", "catalog.fabric_not_found")]
    [InlineData("prints", "catalog.print_not_found")]
    public async Task Renaming_a_missing_option_is_not_found(string kind, string code)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var response = await client.PutAsJsonAsync($"/panel/catalog/{kind}/{Guid.CreateVersion7()}", new { name = "مخمل" }, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(code, await response.ErrorCode());
    }

    [Theory]
    [InlineData("categories")]
    [InlineData("prints")]
    public async Task An_empty_name_is_a_validation_error_on_the_name_field(string kind)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var response = await client.PostAsJsonAsync($"/panel/catalog/{kind}", new { name = "  " }, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single((await response.Body()).GetProperty("errors").EnumerateArray());
        Assert.Equal("name", error.GetProperty("field").GetString());
    }

    [Theory]
    [InlineData("fabrics")]
    [InlineData("prints")]
    public async Task An_anonymous_caller_cannot_read_the_catalog(string kind)
    {
        using var client = factory.CreateBrowserClient();

        var response = await client.GetAsync($"/panel/catalog/{kind}", Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("categories")]
    [InlineData("fabrics")]
    [InlineData("prints")]
    public async Task An_operator_deactivates_an_option_and_activates_it_again(string kind)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var created = await client.PostAsJsonAsync($"/panel/catalog/{kind}", new { name = CatalogApi.UniqueName("گزینه") }, Cancel);
        var id = (await created.Body()).GetProperty("id").GetGuid();
        Assert.True((await created.Body()).GetProperty("isActive").GetBoolean());

        var deactivated = await client.PostAsync($"/panel/catalog/{kind}/{id}/deactivate", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.False((await deactivated.Body()).GetProperty("isActive").GetBoolean());
        Assert.False(await IsActiveInList(client, kind, id));

        var activated = await client.PostAsync($"/panel/catalog/{kind}/{id}/activate", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        Assert.True(await IsActiveInList(client, kind, id));
    }

    [Theory]
    [InlineData("categories", "catalog.category_not_found")]
    [InlineData("fabrics", "catalog.fabric_not_found")]
    [InlineData("prints", "catalog.print_not_found")]
    public async Task Deactivating_a_missing_option_is_not_found(string kind, string code)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var response = await client.PostAsync($"/panel/catalog/{kind}/{Guid.CreateVersion7()}/deactivate", null, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(code, await response.ErrorCode());
    }

    [Fact]
    public async Task An_anonymous_caller_cannot_deactivate_an_option()
    {
        using var operatorClient = await factory.CreateClientAsAsync(Role.Operator);
        var id = await operatorClient.CreateFabricAsync();
        using var anonymous = factory.CreateBrowserClient();

        var response = await anonymous.PostAsync($"/panel/catalog/fabrics/{id}/deactivate", null, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(await IsActiveInList(operatorClient, "fabrics", id));
    }

    private static async Task<bool> IsActiveInList(HttpClient client, string kind, Guid id)
    {
        var list = await (await client.GetAsync($"/panel/catalog/{kind}", Cancel)).Body();
        return Assert.Single(list.EnumerateArray(), item => item.GetProperty("id").GetGuid() == id)
            .GetProperty("isActive").GetBoolean();
    }
}
