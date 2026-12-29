using System.Net.Http.Json;
using System.Text.Json;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>Calls the list of expense categories the way the panel will (ADR 0096).</summary>
internal static class ExpenseCategoryApi
{
    public const string ExpenseCategories = "/panel/expense-categories";

    /// <summary>«اجاره», «متفرقه» and «برداشت شخصی», as the migration put them in the list.</summary>
    public static readonly Guid Rent = new("01a2bf18-c000-7000-8000-000000000001");

    public static readonly Guid Other = new("01a2bf18-c000-7000-8000-000000000008");

    public static readonly Guid Personal = new("01a2bf18-c000-7000-8000-000000000009");

    public static async Task<IReadOnlyList<JsonElement>> GetExpenseCategoriesAsync(this HttpClient client) =>
        [.. (await (await client.GetAsync(ExpenseCategories, Cancel)).OkAsync()).EnumerateArray()];

    public static Task<HttpResponseMessage> PostExpenseCategoryAsync(this HttpClient client, string? name) =>
        client.PostAsJsonAsync(ExpenseCategories, new { name }, Cancel);

    public static Task<HttpResponseMessage> RenameExpenseCategoryAsync(this HttpClient client, Guid id, string? name) =>
        client.PutAsJsonAsync($"{ExpenseCategories}/{id}", new { name }, Cancel);

    public static Task<HttpResponseMessage> RemindOfExpenseAsync(this HttpClient client, Guid id, int? day) =>
        client.PutAsJsonAsync($"{ExpenseCategories}/{id}/reminder", new { day }, Cancel);

    public static Task<HttpResponseMessage> SwitchExpenseCategoryAsync(this HttpClient client, Guid id, bool on) =>
        client.PostAsync($"{ExpenseCategories}/{id}/{(on ? "activate" : "deactivate")}", null, Cancel);
}
