using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Yalfan.Api.IntegrationTests.Catalog;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>Calls the workshop's own accounts the way the panel will (ADR 0093).</summary>
internal static class MoneyAccountApi
{
    public const string MoneyAccounts = "/panel/money-accounts";

    /// <summary>Adds an account and answers it; fails the test if it is refused.</summary>
    public static async Task<JsonElement> CreateMoneyAccountAsync(
        this HttpClient client, long openingBalance = 0, string kind = "bank", string? name = null) =>
        await (await client.PostMoneyAccountAsync(name ?? CatalogApi.UniqueName("ملت"), kind, openingBalance)).OkAsync();

    public static Task<HttpResponseMessage> PostMoneyAccountAsync(this HttpClient client, string? name, string? kind, long? openingBalance) =>
        client.PostAsJsonAsync(MoneyAccounts, new { name, kind, openingBalance }, Cancel);

    public static async Task<JsonElement> GetMoneyAccountAsync(this HttpClient client, Guid account) =>
        await (await client.GetAsync($"{MoneyAccounts}/{account}", Cancel)).OkAsync();

    /// <summary>An account's rows as the page lists them, the last written first.</summary>
    public static async Task<IReadOnlyList<JsonElement>> GetRowsAsync(this HttpClient client, Guid account) =>
        [.. (await (await client.GetAsync($"{MoneyAccounts}/{account}/movements?pageSize=100", Cancel)).OkAsync())
            .GetProperty("items").EnumerateArray()];

    /// <summary>The id of the row written last.</summary>
    public static async Task<Guid> LastRowAsync(this HttpClient client, Guid account) =>
        (await client.GetRowsAsync(account))[0].GetProperty("id").GetGuid();

    /// <summary>Money that came in, or that went out for the rent.</summary>
    public static Task<HttpResponseMessage> PostMoneyAsync(
        this HttpClient client, Guid account, int? revision, string? kind, long? amount, DateOnly? occurredOn, string? reason = "خرید نخ") =>
        client.PostMoneyAsync(account, revision, kind, amount, occurredOn, reason, kind == "out" ? ExpenseCategoryApi.Rent : null);

    public static Task<HttpResponseMessage> PostMoneyAsync(
        this HttpClient client,
        Guid account,
        int? revision,
        string? kind,
        long? amount,
        DateOnly? occurredOn,
        string? reason,
        Guid? expenseCategoryId) =>
        client.PostAsJsonAsync(
            $"{MoneyAccounts}/{account}/movements", new { revision, kind, amount, occurredOn, reason, expenseCategoryId }, Cancel);

    public static Task<HttpResponseMessage> PostOpeningAsync(this HttpClient client, Guid account, int? revision, long? amount) =>
        client.PostAsJsonAsync($"{MoneyAccounts}/{account}/opening", new { revision, amount }, Cancel);

    public static Task<HttpResponseMessage> PostMoveAsync(
        this HttpClient client, Guid account, int? revision, Guid? toAccountId, long? amount, DateOnly? occurredOn) =>
        client.PostAsJsonAsync($"{MoneyAccounts}/{account}/transfers", new { revision, toAccountId, amount, occurredOn }, Cancel);

    public static Task<HttpResponseMessage> PostRowBackAsync(
        this HttpClient client, Guid account, Guid movement, int? revision, string? reason = "اشتباه نوشتم") =>
        client.PostAsJsonAsync($"{MoneyAccounts}/{account}/movements/{movement}/reversal", new { revision, reason }, Cancel);

    public static int RowCount(this JsonElement account) => account.GetProperty("revision").GetInt32();

    /// <summary>The answer of a call that must pass.</summary>
    public static async Task<JsonElement> OkAsync(this HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }
}
