using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>
/// What a deactivated category or stage means (ADR 0022): nothing new points at it, and what already
/// pointed at it keeps it; a deactivated fabric is the store's bags' (PhotoTests). Each test deactivates only rows it made itself,
/// because the tests of a class share one database.
/// </summary>
public sealed class InactiveMasterDataTests(ApiFactory factory) : IClassFixture<ApiFactory>
{

    [Fact]
    public async Task A_new_model_in_an_inactive_category_is_refused()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var category = await client.CreateCategoryAsync();
        var inactive = await client.CreateCategoryAsync();
        await client.DeactivateAsync($"/panel/catalog/categories/{inactive}");

        var refused = await CreateModel(client, inactive);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("catalog.category_inactive", await refused.ErrorCode());
        Assert.Equal(HttpStatusCode.OK, (await CreateModel(client, category)).StatusCode);
    }

    [Fact]
    public async Task A_contractor_or_worker_cannot_newly_tick_an_inactive_stage()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var stage = await client.CreateStageAsync(CatalogApi.UniqueName("دوخت جیب"));
        await client.DeactivateAsync($"/panel/production/stages/{stage}");
        var sewing = await client.SeededStageAsync("دوخت");
        var contractor = await client.CreateContractorAsync(stageIds: [sewing]);

        var newContractor = await client.PostAsJsonAsync(
            ContractorApi.Contractors,
            new { fullName = CatalogApi.UniqueName("علی محمدی"), mobileNumber = ApiFactory.NextMobile(), stageIds = new[] { stage } },
            Cancel);
        var newWorker = await client.PostAsJsonAsync(
            WorkerApi.Workers,
            new
            {
                fullName = CatalogApi.UniqueName("مریم احمدی"),
                mobileNumber = ApiFactory.NextMobile(),
                stageIds = new[] { stage },
                startDate = WorkerApi.StartDate,
            },
            Cancel);
        var ticked = await SaveContractor(client, contractor, [sewing, stage]);

        foreach (var response in new[] { newContractor, newWorker, ticked })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal("parties.stage_inactive", await response.ErrorCode());
        }
    }

    [Fact]
    public async Task A_stage_ticked_before_it_was_deactivated_stays_ticked_and_the_profile_still_saves()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var stage = await client.CreateStageAsync(CatalogApi.UniqueName("دوخت زیپ"));
        var contractor = await client.CreateContractorAsync(stageIds: [stage]);
        await client.DeactivateAsync($"/panel/production/stages/{stage}");

        var saved = await SaveContractor(client, contractor, [stage]);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var ticked = Assert.Single((await saved.Body()).GetProperty("stages").EnumerateArray());
        Assert.Equal(stage, ticked.GetProperty("id").GetGuid());
        Assert.False(ticked.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task An_inactive_stage_leaves_the_rates_of_its_parts_alone()
    {
        // Since 2.0c a rate belongs to a part, not a stage (ADR 0033): the part keeps its kind of
        // work, marked inactive, and its rate, and takes a new one. Whether work is given out at an
        // inactive stage is the work order's question (2.2).
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف مدرسه") });
        var stage = await client.CreateStageAsync(CatalogApi.UniqueName("دوخت بند"));
        var parts = await client.AddPartAsync(product, "بند", "outside", stage);
        var strap = parts.Single(p => p.GetProperty("name").GetString() == "بند").GetProperty("id").GetGuid();
        await client.AddRateAsync(product, strap, 500_000, "2026-01-01");
        await client.DeactivateAsync($"/panel/production/stages/{stage}");

        await client.AddRateAsync(product, strap, 600_000, "2026-12-01");
        var card = await (await client.GetAsync($"/panel/production/rates?productId={product}&on=2026-12-01", Cancel)).Body();

        var rate = Assert.Single(card.GetProperty("parts").EnumerateArray());
        Assert.Equal(600_000, rate.GetProperty("amount").GetInt64());
        Assert.False(rate.GetProperty("part").GetProperty("stage").GetProperty("isActive").GetBoolean());
    }

    private static Task<HttpResponseMessage> CreateModel(HttpClient client, Guid category) =>
        client.PostAsJsonAsync(
            "/panel/catalog/products", new { name = CatalogApi.UniqueName("کوله سفری"), categoryId = category }, Cancel);

    private static Task<HttpResponseMessage> SaveContractor(HttpClient client, JsonElement contractor, Guid[] stageIds) =>
        client.PutAsJsonAsync(
            $"{ContractorApi.Contractors}/{contractor.Id()}",
            new
            {
                fullName = contractor.GetProperty("fullName").GetString(),
                mobileNumber = contractor.GetProperty("mobileNumber").GetString(),
                stageIds,
            },
            Cancel);
}

internal static class ActiveFlagApi
{
    /// <summary>Deactivates the row at this path; fails the test if it is refused.</summary>
    public static async Task DeactivateAsync(this HttpClient client, string path)
    {
        var response = await client.PostAsync($"{path}/deactivate", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
