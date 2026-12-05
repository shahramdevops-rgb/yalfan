using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Parties;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>Calls the work order endpoints the way the panel will, for tests that need a work order and its deliveries first.</summary>
internal static class WorkOrderApi
{
    public const string WorkOrders = "/panel/production/work-orders";

    /// <summary>
    /// A work order of <paramref name="quantity"/> pieces of a new model's outside part «تنه»,
    /// whose rate card says <paramref name="cardRate"/> from 2026-01-01, issued at that rate or at
    /// <paramref name="otherRate"/>, from an open order of 250 of its one bag, to a new contractor
    /// unless one is given, due on 2099-03-20 unless <paramref name="dueOn"/> says otherwise.
    /// Returns its id; its revision is 1.
    /// </summary>
    public static async Task<Guid> IssueWorkOrderAsync(
        this HttpClient client, int quantity, long cardRate, Guid? contractor = null, long? otherRate = null, DateOnly? dueOn = null)
    {
        var (product, _) = await client.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کوله"),
            variants = new[] { new { fabricId = await client.CreateFabricAsync(), colourId = await client.CreateColourAsync() } },
        });
        var details = await (await client.GetAsync($"/panel/catalog/products/{product}", Cancel)).Body();
        var bag = details.GetProperty("variants")[0].GetProperty("id").GetGuid();
        var body = await client.AddOutsidePartAsync(product, "تنه");
        await client.AddRateAsync(product, body, cardRate, "2026-01-01");

        var opened = await client.PostAsJsonAsync(
            "/panel/production/orders",
            new { productId = product, lines = new[] { new { variantId = bag, quantity = 250 } } },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);

        var issued = await client.PostAsJsonAsync(
            WorkOrders,
            new
            {
                productionOrderId = (await opened.Body()).GetProperty("id").GetGuid(),
                partId = body,
                contractorId = contractor ?? (await client.CreateContractorAsync()).Id(),
                quantity,
                dueOn = dueOn ?? new DateOnly(2099, 3, 20),
                rateKind = otherRate is null ? "model" : "other",
                rate = otherRate ?? cardRate,
            },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        return (await issued.Body()).GetProperty("id").GetGuid();
    }

    public static Task<HttpResponseMessage> PostDeliveryAsync(
        this HttpClient client, Guid workOrder, int revision, int accepted, int rework, int rejected) =>
        client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/deliveries", new { revision, accepted, rework, rejected }, Cancel);

    public static Task<HttpResponseMessage> PostCorrectionAsync(
        this HttpClient client, Guid workOrder, Guid delivery, int revision, string reason, int accepted, int rework, int rejected) =>
        client.PostAsJsonAsync(
            $"{WorkOrders}/{workOrder}/deliveries/{delivery}/correction", new { revision, reason, accepted, rework, rejected }, Cancel);

    /// <summary>Records a delivery and answers the work order; fails the test if it is refused.</summary>
    public static async Task<JsonElement> RecordDeliveryAsync(
        this HttpClient client, Guid workOrder, int revision, int accepted, int rework = 0, int rejected = 0)
    {
        var response = await client.PostDeliveryAsync(workOrder, revision, accepted, rework, rejected);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>Corrects a check and answers the work order; fails the test if it is refused.</summary>
    public static async Task<JsonElement> CorrectDeliveryAsync(
        this HttpClient client, Guid workOrder, Guid delivery, int revision, string reason, int accepted, int rework = 0, int rejected = 0)
    {
        var response = await client.PostCorrectionAsync(workOrder, delivery, revision, reason, accepted, rework, rejected);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>
    /// Moves <paramref name="quantity"/> of the pieces still with its contractor to
    /// <paramref name="contractor"/> on a new work order at the model's rate <paramref name="cardRate"/>
    /// (ADR 0036), and answers the work order they were taken from, whose move row names the new
    /// one (<see cref="MovedTo"/>); fails the test if it is refused.
    /// </summary>
    public static async Task<JsonElement> MoveWorkAsync(
        this HttpClient client, Guid workOrder, int revision, int quantity, Guid contractor, long cardRate, DateOnly dueOn)
    {
        var response = await client.PostAsJsonAsync(
            $"{WorkOrders}/{workOrder}/moves",
            new { revision, quantity, contractorId = contractor, dueOn, rateKind = "model", rate = cardRate },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>Cancels a mistaken work order with its reason (ADR 0036); fails the test if it is refused.</summary>
    public static async Task<JsonElement> CancelWorkOrderAsync(this HttpClient client, Guid workOrder, int revision, string reason = "اشتباه صادر شد")
    {
        var response = await client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/cancellation", new { revision, reason }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>The work order as its page reads it; fails the test if it is not found.</summary>
    public static async Task<JsonElement> GetWorkOrderAsync(this HttpClient client, Guid workOrder)
    {
        var response = await client.GetAsync($"{WorkOrders}/{workOrder}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>The new work order the last move of this answer gave its pieces to.</summary>
    public static Guid MovedTo(this JsonElement workOrder) =>
        workOrder.GetProperty("deliveries").EnumerateArray()
            .Last(row => row.GetProperty("kind").GetString() == "move")
            .GetProperty("movedTo").GetProperty("id").GetGuid();

    /// <summary>The id of the work order's row of this number, as an answer lists them.</summary>
    public static Guid DeliveryNumbered(this JsonElement workOrder, int number) =>
        workOrder.GetProperty("deliveries").EnumerateArray().Single(row => row.GetProperty("number").GetInt32() == number).GetProperty("id").GetGuid();
}
