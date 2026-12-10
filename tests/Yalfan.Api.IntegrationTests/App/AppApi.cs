using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Parties;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.App;

/// <summary>A contractor entered by the office and logged in to his app, for the tests of his own routes (ADR 0047).</summary>
internal sealed record LoggedInContractor(Guid Id, string FullName, string Mobile, HttpClient App) : IDisposable
{
    public void Dispose() => App.Dispose();
}

/// <summary>Calls the contractor's app the way the app will (ADR 0047).</summary>
internal static class AppApi
{
    public const string WorkOrders = "/app/work-orders";

    public const string Account = "/app/account";

    /// <summary>
    /// Adds a contractor who sews through the office's client, with a name of his own and the IBAN
    /// given, and logs him in to the app at <c>/app/auth</c> with the code sent to his mobile.
    /// </summary>
    public static async Task<LoggedInContractor> NewAppContractorAsync(this ApiFactory factory, HttpClient office, string? iban = null)
    {
        var fullName = CatalogApi.UniqueName("پیمانکار");
        var mobile = ApiFactory.NextMobile();
        var id = (await office.CreateContractorAsync(fullName, mobile, iban)).Id();

        var app = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });
        var login = await factory.AppLoginAsync(app, mobile);
        app.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await login.Body()).GetProperty("accessToken").GetString());

        return new LoggedInContractor(id, fullName, mobile, app);
    }

    /// <summary>Reads one of his routes; fails the test unless it answers 200.</summary>
    public static async Task<JsonElement> ReadAsync(this LoggedInContractor contractor, string path)
    {
        var response = await contractor.App.GetAsync(path, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    public static async Task<List<Guid>> OwnWorkOrderIdsAsync(this LoggedInContractor contractor) =>
        (await contractor.ReadAsync(WorkOrders)).GetProperty("workOrders").EnumerateArray()
            .Select(workOrder => workOrder.GetProperty("id").GetGuid())
            .ToList();

    /// <summary>
    /// Every string anywhere in an answer, read from the parsed JSON: the API escapes Persian as
    /// <c>\uXXXX</c>, so searching the raw text for a name would find nothing and prove nothing.
    /// </summary>
    public static List<string> AllStrings(this JsonElement element)
    {
        var strings = new List<string>();
        Collect(element);
        return strings;

        void Collect(JsonElement value)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.String:
                    strings.Add(value.GetString()!);
                    break;
                case JsonValueKind.Object:
                    foreach (var property in value.EnumerateObject())
                    {
                        strings.Add(property.Name);
                        Collect(property.Value);
                    }

                    break;
                case JsonValueKind.Array:
                    foreach (var item in value.EnumerateArray())
                    {
                        Collect(item);
                    }

                    break;
            }
        }
    }

    /// <summary>
    /// Asserts that the object holds no field outside <paramref name="allowed"/>: a field added for
    /// the office must not reach a contractor unseen (ADR 0047).
    /// </summary>
    public static void AssertOnlyFields(this JsonElement value, params string[] allowed) =>
        Assert.Subset(allowed.ToHashSet(), value.EnumerateObject().Select(property => property.Name).ToHashSet());
}
