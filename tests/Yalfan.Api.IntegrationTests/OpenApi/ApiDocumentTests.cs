using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests.OpenApi;

/// <summary>
/// Each frontend's typed client is generated from its committed contract (ADR 0014):
/// <c>web/panel/openapi/panel.json</c> for the panel, <c>web/contractor/openapi/app.json</c> for the
/// contractors' app (ADR 0049), <c>web/store/openapi/store.json</c> for the store (ADR 0060). These tests keep each file equal to what the API really serves, so a
/// frontend's types cannot drift away from the API without a red test, and keep each document to
/// its own door's routes.
/// </summary>
public sealed class ApiDocumentTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Each document: its name, the frontend's folder that commits it, and a route it must hold.</summary>
    public static TheoryData<string, string, string> Documents => new()
    {
        { "panel", "panel", "/panel/auth/login" },
        { "app", "contractor", "/app/account" },
        { "store", "store", "/store/{locale}/catalog" },
    };

    [Theory]
    [MemberData(nameof(Documents))]
    public async Task The_committed_contract_matches_the_api(string document, string frontend, string _)
    {
        var served = await ServedDocument(document);
        var path = ContractPath(frontend, document);
        var committed = File.Exists(path) ? JsonNode.Parse(await File.ReadAllTextAsync(path, Cancel)) : null;

        if (!JsonNode.DeepEquals(served, committed))
        {
            // Rewritten so that `git diff` shows exactly what changed in the contract.
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, served.ToJsonString(Indented) + "\n", Cancel);
            Assert.Fail(
                $"The {document} API contract changed, so {path} was rewritten. Review it with git diff, " +
                "commit it with the API change, and run the tests again. The frontend's types are " +
                "regenerated from it on its next dev, build or test run.");
        }
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public async Task Each_document_holds_only_its_own_doors_routes(string document, string _, string mustHold)
    {
        var paths = (await ServedDocument(document))["paths"]!.AsObject().Select(path => path.Key).ToList();

        Assert.Contains(mustHold, paths);
        // The test host also maps /sample (ApiFactory); it must stay out of every document, and each
        // door's routes out of the other's. The store's holds its customers' door too (ADR 0099).
        string[] doors = document == "store" ? ["/store/", "/customer/"] : [$"/{document}/"];
        Assert.All(paths, path => Assert.Contains(doors, door => path.StartsWith(door, StringComparison.Ordinal)));
        Assert.All(doors, door => Assert.Contains(paths, path => path.StartsWith(door, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("panel")]
    [InlineData("app")]
    [InlineData("store")]
    public async Task The_documents_are_not_served_in_production(string document)
    {
        using var production = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            // Production also needs the panel's domain and the proxy's network (ADR 0008).
            builder.UseSetting("AllowedHosts", "localhost");
            builder.UseSetting("Proxy:KnownNetworks:0", "172.29.88.0/24");
            // The log SMS provider stops the start outside Development and Testing (ADR 0012).
            // This test is about the OpenAPI route, so that guard is lifted here only.
            builder.ConfigureTestServices(services => services.RemoveAll<IValidateOptions<SmsOptions>>());
        });

        var response = await production.CreateClient().GetAsync($"/openapi/{document}.json", Cancel);

        Assert.False(response.IsSuccessStatusCode);
    }

    private async Task<JsonNode> ServedDocument(string document)
    {
        using var client = factory.CreateClient();
        return JsonNode.Parse(await client.GetStringAsync($"/openapi/{document}.json", Cancel))!;
    }

    private static string ContractPath(string frontend, string document)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Yalfan.slnx")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            throw new InvalidOperationException("The repository root (Yalfan.slnx) was not found above the test output.");
        }

        return Path.Combine(directory.FullName, "web", frontend, "openapi", $"{document}.json");
    }
}
