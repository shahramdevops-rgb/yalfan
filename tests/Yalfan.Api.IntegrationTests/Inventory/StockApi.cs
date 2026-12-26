using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Inventory;

/// <summary>Calls a material's stock the way the panel will.</summary>
internal static class StockApi
{
    public static async Task<JsonElement> GetStockAsync(this HttpClient client, Guid material) =>
        await (await client.GetAsync($"{MaterialApi.Materials}/{material}/stock", Cancel)).OkBodyAsync();

    /// <summary>
    /// «خریدیم», from a page that saw every row; fails the test if it is refused. Of the last count's own day it came
    /// after the count, unless <paramref name="onShelf"/> says otherwise.
    /// </summary>
    public static async Task<JsonElement> PurchaseAsync(
        this HttpClient client, Guid material, decimal amount, DateOnly receivedOn, bool onShelf = false) =>
        await (await client.PostPurchaseAsync(
            material, (await client.GetStockAsync(material)).Revision(), amount, receivedOn, onShelfAtCount: onShelf)).OkBodyAsync();

    /// <summary>«شمردیم», from a page that saw every row; fails the test if it is refused.</summary>
    public static async Task<JsonElement> CountAsync(this HttpClient client, Guid material, decimal amount) =>
        await (await client.PostCountAsync(material, (await client.GetStockAsync(material)).Revision(), amount)).OkBodyAsync();

    /// <summary>Takes a row back, from a page that saw every row; fails the test if it is refused.</summary>
    public static async Task<JsonElement> TakeBackAsync(this HttpClient client, Guid material, Guid movement, string reason = "اشتباه نوشتم") =>
        await (await client.PostTakeBackAsync(material, movement, (await client.GetStockAsync(material)).Revision(), reason)).OkBodyAsync();

    public static Task<HttpResponseMessage> PostPurchaseAsync(
        this HttpClient client,
        Guid material,
        int? revision,
        decimal? amount,
        DateOnly? receivedOn,
        string? unit = "metre",
        bool? onShelfAtCount = false) =>
        client.PostAsJsonAsync(
            $"{MaterialApi.Materials}/{material}/purchases", new { revision, unit, amount, receivedOn, onShelfAtCount }, Cancel);

    public static Task<HttpResponseMessage> PostCountAsync(
        this HttpClient client, Guid material, int? revision, decimal? amount, string? unit = "metre") =>
        client.PostAsJsonAsync($"{MaterialApi.Materials}/{material}/counts", new { revision, unit, amount }, Cancel);

    public static Task<HttpResponseMessage> PostTakeBackAsync(
        this HttpClient client, Guid material, Guid movement, int? revision, string? reason) =>
        client.PostAsJsonAsync($"{MaterialApi.Materials}/{material}/movements/{movement}/reversal", new { revision, reason }, Cancel);

    public static int Revision(this JsonElement stock) => stock.GetProperty("revision").GetInt32();

    public static decimal? OnHand(this JsonElement stock) =>
        stock.GetProperty("onHand") is { ValueKind: not JsonValueKind.Null } onHand ? onHand.GetDecimal() : null;

    public static IReadOnlyList<JsonElement> Movements(this JsonElement stock) => [.. stock.GetProperty("movements").EnumerateArray()];

    /// <summary>The id of the row written last.</summary>
    public static Guid LastMovement(this JsonElement stock) => stock.Movements()[^1].GetProperty("id").GetGuid();

    private static async Task<JsonElement> OkBodyAsync(this HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }
}
