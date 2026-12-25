using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Yalfan.Api.IntegrationTests.Catalog;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Inventory;

/// <summary>Calls the materials' endpoints the way the panel will, for tests that need some rows first.</summary>
internal static class MaterialApi
{
    public const string Materials = "/panel/inventory/materials";

    /// <summary>Adds a material and returns it; fails the test if it is refused.</summary>
    public static async Task<JsonElement> CreateMaterialAsync(
        this HttpClient client,
        string? name = null,
        string unit = "piece",
        decimal? lowLevel = null)
    {
        var response = await client.PostAsJsonAsync(
            Materials, new { name = name ?? CatalogApi.UniqueName("سگک"), unit, lowLevel }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Body();
    }
}
