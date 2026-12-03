using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Production.WorkOrderApi;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>
/// The reads of issuing (task 2.9) and receiving (2.9b): a contractor's jobs, the open orders'
/// outside parts of his kinds of work with pieces left; his work orders with pieces still with him,
/// and those all back and not settled; and who has work at all. The tests of a class share a
/// database, so each reads only the orders, work orders and contractors it made.
/// </summary>
public sealed class ContractorWorkTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Orders = "/panel/production/orders";
    private const long CardRate = 1_000_000;
    private const string Due = "2099-03-20";

    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task His_jobs_are_the_open_orders_outside_parts_of_his_kinds_of_work_with_pieces_left()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var sewer = (await client.CreateContractorAsync()).Id();

        var model = await NewModelAsync(client);
        var body = await client.AddOutsidePartAsync(model.Product, "تنه");
        var handle = await client.AddOutsidePartAsync(model.Product, "دسته");
        var pocket = await client.AddOutsidePartAsync(model.Product, "جیب");
        var packed = await AddPartAsync(client, model.Product, "بسته", "outside", await client.SeededStageAsync("بسته‌بندی"));
        var off = await client.AddOutsidePartAsync(model.Product, "زیپ");
        await client.AddRateAsync(model.Product, body, CardRate, "2026-01-01");
        await client.AddRateAsync(model.Product, handle, CardRate, "2026-01-01");
        await client.AddRateAsync(model.Product, packed, CardRate, "2026-01-01");
        await client.AddRateAsync(model.Product, off, CardRate, "2026-01-01");
        var switchedOff = await client.PostAsync($"/panel/production/products/{model.Product}/parts/{off}/deactivate", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, switchedOff.StatusCode);

        var first = await OpenOrderAsync(client, model, 300);
        var second = await OpenOrderAsync(client, model, 100);
        var closed = await OpenOrderAsync(client, model, 50);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"{Orders}/{closed}/close", new { revision = 1 }, Cancel)).StatusCode);

        // The handle of the first order is all given out; its body only in part.
        await IssueAsync(client, first, handle, 300);
        await IssueAsync(client, first, body, 120);

        var jobs = (await JobsAsync(client, sewer)).Where(job => job.Order == first || job.Order == second).ToList();

        // The oldest order first, each order's parts in the model's order; the packing part (not
        // his kind of work), the switched-off part, the inside parts and the closed order are not
        // offered; the pocket, with no rate, is offered and says so.
        Assert.Equal(
            [
                new Job(first, "تنه", 180, true),
                new Job(first, "جیب", 300, false),
                new Job(second, "تنه", 100, true),
                new Job(second, "دسته", 100, true),
                new Job(second, "جیب", 100, false),
            ],
            jobs);
        Assert.DoesNotContain(await JobsAsync(client, sewer), job => job.Order == closed);
    }

    [Fact]
    public async Task His_jobs_name_him_and_the_model_and_count_pieces_taken_back_as_left()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = await client.CreateContractorAsync(fullName: CatalogApi.UniqueName("رضا کریمی"));
        var model = await NewModelAsync(client);
        var body = await client.AddOutsidePartAsync(model.Product, "تنه");
        await client.AddRateAsync(model.Product, body, CardRate, "2026-01-01");
        var order = await OpenOrderAsync(client, model, 200);

        var mistaken = await IssueAsync(client, order, body, 200);
        var cancelled = await client.PostAsJsonAsync($"{WorkOrders}/{mistaken}/cancellation", new { revision = 1, reason = "تعداد اشتباه بود" }, Cancel);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        var answer = await GetBodyAsync(client, $"/panel/production/contractors/{contractor.Id()}/jobs");

        Assert.Equal(contractor.GetProperty("fullName").GetString(), answer.GetProperty("contractor").GetProperty("fullName").GetString());
        Assert.True(answer.GetProperty("contractor").GetProperty("isActive").GetBoolean());
        var job = answer.GetProperty("jobs").EnumerateArray().Single(each => each.GetProperty("order").GetProperty("id").GetGuid() == order);
        Assert.Equal(200, job.GetProperty("piecesLeft").GetInt32());
        Assert.Equal(model.Name, job.GetProperty("product").GetProperty("name").GetString());
        Assert.Equal("دوخت", job.GetProperty("part").GetProperty("stage").GetProperty("name").GetString());
        Assert.Equal(Due, job.GetProperty("order").GetProperty("dueOn").GetString());
    }

    [Fact]
    public async Task His_open_work_orders_are_those_with_pieces_still_with_him_the_one_due_first_at_the_top()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var him = (await client.CreateContractorAsync()).Id();
        var other = (await client.CreateContractorAsync()).Id();
        var model = await NewModelAsync(client);
        var body = await client.AddOutsidePartAsync(model.Product, "تنه");
        await client.AddRateAsync(model.Product, body, CardRate, "2026-01-01");
        var order = await OpenOrderAsync(client, model, 500);

        var later = await IssueAsync(client, order, body, 100, him, Due);
        var sooner = await IssueAsync(client, order, body, 60, him, Iso(Today.AddDays(2)));
        await client.RecordDeliveryAsync(sooner, 1, 40, rework: 5, rejected: 3);
        var finished = await IssueAsync(client, order, body, 30, him);
        await client.RecordDeliveryAsync(finished, 1, 30);
        var cancelled = await IssueAsync(client, order, body, 20, him);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync($"{WorkOrders}/{cancelled}/cancellation", new { revision = 1, reason = "اشتباه" }, Cancel)).StatusCode);
        await IssueAsync(client, order, body, 10, other);

        var open = await OpenWorkOrdersAsync(client, him);

        Assert.Equal([sooner, later], open.Select(row => row.GetProperty("id").GetGuid()));
        var first = open[0];
        Assert.Equal(60, first.GetProperty("quantity").GetInt32());
        Assert.Equal(17, first.GetProperty("outstanding").GetInt32());
        Assert.Equal(5, first.GetProperty("reworkOutstanding").GetInt32());
        Assert.False(first.GetProperty("isLate").GetBoolean());
        Assert.Equal("تنه", first.GetProperty("part").GetProperty("name").GetString());
        Assert.Equal(model.Name, first.GetProperty("product").GetProperty("name").GetString());
        Assert.Equal(order, first.GetProperty("productionOrder").GetProperty("id").GetGuid());
        Assert.False(first.TryGetProperty("rate", out _));

        // Three days on, the one due in two days is late. The login of three days ago has expired.
        factory.Time.Advance(TimeSpan.FromDays(3));
        using var afterwards = await factory.CreateClientAsAsync(Role.Operator);
        var lateOnes = (await OpenWorkOrdersAsync(afterwards, him)).Select(row => row.GetProperty("isLate").GetBoolean());
        Assert.Equal([true, false], lateOnes);
    }

    [Fact]
    public async Task His_finished_work_orders_are_those_all_back_and_not_settled_the_newest_first()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var him = (await client.CreateContractorAsync()).Id();
        var (order, body) = await OrderWithBodyAsync(client);

        var first = await IssueAsync(client, order, body, 30, him);
        await client.RecordDeliveryAsync(first, 1, 28, rejected: 2);
        var settled = await IssueAsync(client, order, body, 40, him);
        await client.RecordDeliveryAsync(settled, 1, 40);
        Assert.Equal(HttpStatusCode.OK, (await SettleAsync(client, him, settled, 2)).StatusCode);
        var second = await IssueAsync(client, order, body, 10, him);
        await client.RecordDeliveryAsync(second, 1, 10);
        await CancelAsync(client, await IssueAsync(client, order, body, 20, him));
        // Back for rework: still with him, so open and not finished.
        var rework = await IssueAsync(client, order, body, 5, him);
        await client.RecordDeliveryAsync(rework, 1, 0, rework: 5);

        var answer = await GetBodyAsync(client, $"/panel/production/contractors/{him}/open-work-orders");

        Assert.Equal([rework], Ids(answer.GetProperty("workOrders")));
        Assert.Equal([second, first], Ids(answer.GetProperty("finished")));
        var row = answer.GetProperty("finished")[1];
        Assert.Equal(30, row.GetProperty("quantity").GetInt32());
        Assert.Equal(0, row.GetProperty("outstanding").GetInt32());
        Assert.False(row.GetProperty("isLate").GetBoolean());
        Assert.False(row.TryGetProperty("rate", out _));
    }

    [Fact]
    public async Task Who_has_work_names_each_contractor_with_his_work_orders_a_switched_off_one_too()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var name = CatalogApi.UniqueName("نادر");
        var busy = (await client.CreateContractorAsync(fullName: $"ب {name}")).Id();
        var finishedOnly = (await client.CreateContractorAsync(fullName: $"آ {name}")).Id();
        var none = (await client.CreateContractorAsync(fullName: $"پ {name}")).Id();
        var (order, body) = await OrderWithBodyAsync(client);

        var open = await IssueAsync(client, order, body, 100, busy, Iso(Today.AddDays(1)));
        await client.RecordDeliveryAsync(open, 1, 60, rework: 10, rejected: 5);
        var untouched = await IssueAsync(client, order, body, 20, busy);
        var back = await IssueAsync(client, order, body, 30, finishedOnly);
        await client.RecordDeliveryAsync(back, 1, 30);
        await CancelAsync(client, await IssueAsync(client, order, body, 40, none));
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/panel/parties/contractors/{busy}/deactivate", null, Cancel)).StatusCode);

        var mine = (await OpenWorkAsync(client))
            .Where(row => row.GetProperty("contractor").GetProperty("fullName").GetString()!.EndsWith(name, StringComparison.Ordinal))
            .ToList();

        // In Persian alphabetical order; the one whose only work order was cancelled has no work.
        Assert.Equal([finishedOnly, busy], mine.Select(row => row.GetProperty("contractor").GetProperty("id").GetGuid()));
        Assert.Equal(0, mine[0].GetProperty("outstanding").GetInt32());
        Assert.Equal([back], Ids(mine[0].GetProperty("workOrders")));

        var his = mine[1];
        Assert.False(his.GetProperty("contractor").GetProperty("isActive").GetBoolean());
        Assert.Equal(55, his.GetProperty("outstanding").GetInt32());
        Assert.Equal(10, his.GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal([open, untouched], Ids(his.GetProperty("workOrders")));
        Assert.Equal([35, 20], his.GetProperty("workOrders").EnumerateArray().Select(row => row.GetProperty("outstanding").GetInt32()));
        Assert.False(his.TryGetProperty("rate", out _));

        // Two days on, the one due tomorrow is late, here and on its own page (ADR 0042, one rule).
        Assert.False((await GetBodyAsync(client, $"{WorkOrders}/{open}")).GetProperty("isLate").GetBoolean());
        factory.Time.Advance(TimeSpan.FromDays(2));
        using var afterwards = await factory.CreateClientAsAsync(Role.Operator);
        var later = (await OpenWorkAsync(afterwards)).Single(row => row.GetProperty("contractor").GetProperty("id").GetGuid() == busy);
        Assert.Equal([true, false], later.GetProperty("workOrders").EnumerateArray().Select(row => row.GetProperty("isLate").GetBoolean()));
        Assert.True((await GetBodyAsync(afterwards, $"{WorkOrders}/{open}")).GetProperty("isLate").GetBoolean());

        using var anonymous = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/panel/production/open-work", Cancel)).StatusCode);
    }

    [Fact]
    public async Task An_unknown_contractor_is_not_found_and_neither_read_is_open_without_a_login()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var nobody = Guid.CreateVersion7();

        foreach (var path in new[] { "jobs", "open-work-orders" })
        {
            var response = await client.GetAsync($"/panel/production/contractors/{nobody}/{path}", Cancel);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("production.contractor_not_found", await response.ErrorCode());

            using var anonymous = factory.CreateBrowserClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/panel/production/contractors/{nobody}/{path}", Cancel)).StatusCode);
        }
    }

    private static List<Guid> Ids(JsonElement rows) =>
        rows.EnumerateArray().Select(row => row.GetProperty("id").GetGuid()).ToList();

    private static async Task<List<JsonElement>> OpenWorkAsync(HttpClient client) =>
        (await GetBodyAsync(client, "/panel/production/open-work")).EnumerateArray().ToList();

    /// <summary>An open order of 500 of a new model, with its one outside part, which has a rate.</summary>
    private static async Task<(Guid Order, Guid Body)> OrderWithBodyAsync(HttpClient client)
    {
        var model = await NewModelAsync(client);
        var body = await client.AddOutsidePartAsync(model.Product, "تنه");
        await client.AddRateAsync(model.Product, body, CardRate, "2026-01-01");
        return (await OpenOrderAsync(client, model, 500), body);
    }

    private static async Task CancelAsync(HttpClient client, Guid workOrder)
    {
        var cancelled = await client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/cancellation", new { revision = 1, reason = "اشتباه" }, Cancel);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
    }

    private static Task<HttpResponseMessage> SettleAsync(HttpClient client, Guid contractor, Guid workOrder, int revision) =>
        client.PostAsJsonAsync(
            $"/panel/ledger/contractors/{contractor}/settlements",
            new { workOrders = new[] { new { id = workOrder, revision } } },
            Cancel);

    private static async Task<Model> NewModelAsync(HttpClient client)
    {
        var name = CatalogApi.UniqueName("کوله");
        var (product, _) = await client.CreateProductAsync(new
        {
            name,
            variants = new[] { new { fabricId = await client.CreateFabricAsync(), colourId = await client.CreateColourAsync() } },
        });
        var details = await GetBodyAsync(client, $"/panel/catalog/products/{product}");
        return new Model(product, name, details.GetProperty("variants")[0].GetProperty("id").GetGuid());
    }

    private static async Task<Guid> AddPartAsync(HttpClient client, Guid product, string name, string place, Guid stageId)
    {
        var parts = await client.AddPartAsync(product, name, place, stageId);
        return parts.Single(part => part.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> OpenOrderAsync(HttpClient client, Model model, int pieces)
    {
        var opened = await client.PostAsJsonAsync(
            Orders, new { productId = model.Product, lines = new[] { new { variantId = model.Bag, quantity = pieces } }, dueOn = Due }, Cancel);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        return (await opened.Body()).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> IssueAsync(HttpClient client, Guid order, Guid part, int quantity, Guid? contractor = null, string dueOn = Due)
    {
        var issued = await client.PostAsJsonAsync(
            WorkOrders,
            new
            {
                productionOrderId = order,
                partId = part,
                contractorId = contractor ?? (await client.CreateContractorAsync()).Id(),
                quantity,
                dueOn,
                rateKind = "model",
                rate = CardRate,
            },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        return (await issued.Body()).GetProperty("id").GetGuid();
    }

    private static async Task<List<Job>> JobsAsync(HttpClient client, Guid contractor) =>
        (await GetBodyAsync(client, $"/panel/production/contractors/{contractor}/jobs"))
            .GetProperty("jobs")
            .EnumerateArray()
            .Select(job => new Job(
                job.GetProperty("order").GetProperty("id").GetGuid(),
                job.GetProperty("part").GetProperty("name").GetString(),
                job.GetProperty("piecesLeft").GetInt32(),
                job.GetProperty("hasRate").GetBoolean()))
            .ToList();

    private static async Task<List<JsonElement>> OpenWorkOrdersAsync(HttpClient client, Guid contractor) =>
        (await GetBodyAsync(client, $"/panel/production/contractors/{contractor}/open-work-orders"))
            .GetProperty("workOrders")
            .EnumerateArray()
            .ToList();

    private static async Task<JsonElement> GetBodyAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private sealed record Model(Guid Product, string Name, Guid Bag);

    private sealed record Job(Guid Order, string? Part, int PiecesLeft, bool HasRate);
}
