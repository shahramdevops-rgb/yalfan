using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Production.WorkOrderApi;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>
/// A production order's progress (task 2.8, ADR 0042): read with the order, from its work orders,
/// and the two counts typed from the floor, the pieces cut and the bags ready. The roadmap's
/// check: "300 ordered, 300 cut, 220 sewn, 180 ready" comes from one answer.
/// </summary>
public sealed class ProductionProgressTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Orders = "/panel/production/orders";
    private const long CardRate = 1_000_000;

    /// <summary>Far enough ahead that the fake clock, which only moves forward, never passes it.</summary>
    private const string Due = "2099-03-20";

    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task The_order_answers_its_progress_ordered_cut_sewn_and_ready_in_one_read()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client, "تنه", "دسته");

        var body = await IssueAsync(client, job, job.Parts["تنه"], 220);
        await client.RecordDeliveryAsync(body, 1, 220);
        var handle = await IssueAsync(client, job, job.Parts["دسته"], 300);
        await client.RecordDeliveryAsync(handle, 1, 250, rework: 10, rejected: 5);
        var counted = await RecordCountsAsync(client, job.Order, (await GetAsync(client, job.Order)).Revision(), cut: 300, ready: 180);

        var progress = (await GetAsync(client, job.Order)).GetProperty("progress");
        Assert.Equal(counted.GetProperty("progress").ToString(), progress.ToString());

        Assert.Equal(300, progress.GetProperty("ordered").GetInt32());
        Assert.Equal(300, progress.GetProperty("cut").GetInt32());
        Assert.Equal(220, progress.GetProperty("sewn").GetInt32());
        Assert.Equal(180, progress.GetProperty("ready").GetInt32());

        // Each outside part in the model's order, with its kind of work; the inside parts are not listed.
        var parts = progress.GetProperty("parts").EnumerateArray().ToList();
        Assert.Equal(["تنه", "دسته"], parts.Select(p => p.GetProperty("part").GetProperty("name").GetString()));
        Assert.Equal("دوخت", parts[0].GetProperty("part").GetProperty("stage").GetProperty("name").GetString());
        Assert.Equal(
            new PartNumbers(Given: 300, Left: 0, Out: 45, Rework: 10, Late: 0, Accepted: 250, Rejected: 5),
            PartNumbers.Of(parts[1]));
        Assert.Equal(
            new PartNumbers(Given: 220, Left: 80, Out: 0, Rework: 0, Late: 0, Accepted: 220, Rejected: 0),
            PartNumbers.Of(parts[0]));
    }

    [Fact]
    public async Task A_new_order_has_nothing_typed_and_nothing_sewn()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var job = await NewJobAsync(client, "تنه");

        var progress = (await GetAsync(client, job.Order)).GetProperty("progress");

        Assert.Equal(300, progress.GetProperty("ordered").GetInt32());
        Assert.Equal(JsonValueKind.Null, progress.GetProperty("cut").ValueKind);
        Assert.Equal(JsonValueKind.Null, progress.GetProperty("ready").ValueKind);
        Assert.Equal(0, progress.GetProperty("sewn").GetInt32());
        var body = Assert.Single(progress.GetProperty("parts").EnumerateArray());
        Assert.Equal(new PartNumbers(0, 300, 0, 0, 0, 0, 0), PartNumbers.Of(body));
    }

    [Fact]
    public async Task Moved_and_cancelled_work_is_counted_once_and_late_pieces_are_counted()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client, "تنه");
        var part = job.Parts["تنه"];

        var first = await IssueAsync(client, job, part, 100, dueOn: Iso(Today.AddDays(2)));
        await client.RecordDeliveryAsync(first, 1, 20);
        var moved = await client.PostAsJsonAsync(
            $"{WorkOrders}/{first}/moves",
            new { revision = 2, quantity = 30, contractorId = (await client.CreateContractorAsync()).Id(), dueOn = Due, rateKind = "model", rate = CardRate },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);

        var mistaken = await IssueAsync(client, job, part, 50);
        var cancelled = await client.PostAsJsonAsync($"{WorkOrders}/{mistaken}/cancellation", new { revision = 1, reason = "تعداد اشتباه بود" }, Cancel);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        var numbers = PartNumbers.Of((await GetAsync(client, job.Order)).GetProperty("progress").GetProperty("parts")[0]);
        Assert.Equal(new PartNumbers(Given: 100, Left: 200, Out: 80, Rework: 0, Late: 0, Accepted: 20, Rejected: 0), numbers);

        // Three days on, the first work order's 50 pieces still with him are late; the moved 30 are
        // not. The login of three days ago has expired, so the page is read by a new one.
        factory.Time.Advance(TimeSpan.FromDays(3));
        using var later = await factory.CreateClientAsAsync(Role.Operator);
        var late = PartNumbers.Of((await GetAsync(later, job.Order)).GetProperty("progress").GetProperty("parts")[0]);
        Assert.Equal(50, late.Late);
    }

    [Fact]
    public async Task The_counts_are_typed_again_and_emptied_and_saving_the_bags_keeps_them()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client, "تنه");

        var first = await RecordCountsAsync(client, job.Order, 1, cut: 120, ready: null);
        Assert.Equal(2, first.Revision());
        Assert.Equal(120, first.GetProperty("progress").GetProperty("cut").GetInt32());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("progress").GetProperty("ready").ValueKind);

        // Not capped by the ordered pieces: the floor's number is typed as seen.
        var second = await RecordCountsAsync(client, job.Order, 2, cut: 310, ready: 0);
        Assert.Equal(310, second.GetProperty("progress").GetProperty("cut").GetInt32());
        Assert.Equal(0, second.GetProperty("progress").GetProperty("ready").GetInt32());

        // The same numbers again keep the revision, so another open page is not made stale.
        Assert.Equal(3, (await RecordCountsAsync(client, job.Order, 3, cut: 310, ready: 0)).Revision());

        // The bags' change sends no counts and keeps them.
        var bags = await client.PutAsJsonAsync(
            $"{Orders}/{job.Order}", new { revision = 3, lines = new[] { new { variantId = job.Bag, quantity = 290 } }, dueOn = Due }, Cancel);
        Assert.Equal(HttpStatusCode.OK, bags.StatusCode);
        var afterBags = await bags.Body();
        Assert.Equal(4, afterBags.Revision());
        Assert.Equal(310, afterBags.GetProperty("progress").GetProperty("cut").GetInt32());

        var emptied = await RecordCountsAsync(client, job.Order, 4, cut: null, ready: null);
        Assert.Equal(JsonValueKind.Null, emptied.GetProperty("progress").GetProperty("cut").ValueKind);
    }

    [Fact]
    public async Task A_started_order_takes_its_counts_a_closed_one_and_a_stale_page_do_not()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client, "تنه");
        await IssueAsync(client, job, job.Parts["تنه"], 100);

        // Issuing raised the order's revision to 2.
        var started = await GetAsync(client, job.Order);
        Assert.True(started.GetProperty("isStarted").GetBoolean());
        await RecordCountsAsync(client, job.Order, started.Revision(), cut: 300, ready: null);

        var stale = await PutCountsAsync(client, job.Order, started.Revision(), cut: 1, ready: 1);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("production.order_changed", await stale.ErrorCode());

        var closed = await client.PostAsJsonAsync($"{Orders}/{job.Order}/close", new { revision = 3 }, Cancel);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        var refused = await PutCountsAsync(client, job.Order, 4, cut: 300, ready: 300);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("production.order_closed", await refused.ErrorCode());

        var progress = (await GetAsync(client, job.Order)).GetProperty("progress");
        Assert.Equal(300, progress.GetProperty("cut").GetInt32());
        Assert.Equal(JsonValueKind.Null, progress.GetProperty("ready").ValueKind);
    }

    [Fact]
    public async Task Of_five_saves_of_the_counts_at_once_from_one_revision_only_one_is_kept()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client, "تنه");

        var saves = await Task.WhenAll(Enumerable.Range(1, 5).Select(cut => PutCountsAsync(client, job.Order, 1, cut, ready: null)));

        var kept = Assert.Single(saves, save => save.StatusCode == HttpStatusCode.OK);
        foreach (var refused in saves.Where(save => save != kept))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("production.order_changed", await refused.ErrorCode());
        }

        var order = await GetAsync(client, job.Order);
        Assert.Equal(2, order.Revision());
        Assert.Equal((await kept.Body()).GetProperty("progress").GetProperty("cut").GetInt32(), order.GetProperty("progress").GetProperty("cut").GetInt32());
    }

    [Fact]
    public async Task Each_wrong_field_is_named_and_an_unknown_order_is_not_found()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client, "تنه");

        Assert.Equal("validation.out_of_range", await FieldCodeAsync(await PutCountsAsync(client, job.Order, 1, cut: -1, ready: null), "cut"));
        Assert.Equal("validation.out_of_range", await FieldCodeAsync(await PutCountsAsync(client, job.Order, 1, cut: null, ready: 50_000_001), "ready"));
        Assert.Equal("validation.required", await FieldCodeAsync(await PutCountsAsync(client, job.Order, null, cut: 1, ready: 1), "revision"));

        var missing = await PutCountsAsync(client, Guid.CreateVersion7(), 1, cut: 1, ready: 1);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("production.order_not_found", await missing.ErrorCode());
    }

    [Fact]
    public async Task Typing_the_counts_is_audited_without_the_revision()
    {
        using var client = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var job = await NewJobAsync(client, "تنه");

        await RecordCountsAsync(client, job.Order, 1, cut: 280, ready: null);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entityId = job.Order.ToString();
        var entry = await db.AuditEntries.AsNoTracking()
            .Where(e => e.EntityType == "production_orders" && e.EntityId == entityId && e.Action == AuditAction.Updated)
            .SingleAsync(Cancel);
        Assert.Equal(session.User.Id, entry.UserId);
        using var changes = JsonDocument.Parse(entry.Changes);
        Assert.Equal(280, changes.RootElement.GetProperty("cutCount").GetProperty("new").GetInt32());
        Assert.False(changes.RootElement.TryGetProperty("readyCount", out _));
        Assert.False(changes.RootElement.TryGetProperty("revision", out _));
    }

    [Fact]
    public async Task Every_staff_role_types_the_counts_and_nobody_else()
    {
        foreach (var role in new[] { Role.Owner, Role.Manager, Role.Operator })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var job = await NewJobAsync(staff, "تنه");
            await RecordCountsAsync(staff, job.Order, 1, cut: 10, ready: 5);
        }

        using var anonymous = factory.CreateBrowserClient();
        var refused = await PutCountsAsync(anonymous, Guid.CreateVersion7(), 1, cut: 1, ready: 1);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }

    /// <summary>
    /// A new model with one bag, the three inside parts every model starts with and the outside
    /// parts named, each with a rate, and an open order of 300 of its bag.
    /// </summary>
    private static async Task<Job> NewJobAsync(HttpClient client, params string[] outsideParts)
    {
        var (product, _) = await client.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کوله"),
            variants = new[] { new { fabricId = await client.CreateFabricAsync(), colourId = await client.CreateColourAsync() } },
        });
        var details = await (await client.GetAsync($"/panel/catalog/products/{product}", Cancel)).Body();
        var bag = details.GetProperty("variants")[0].GetProperty("id").GetGuid();

        var parts = new Dictionary<string, Guid>();
        foreach (var name in outsideParts)
        {
            parts[name] = await client.AddOutsidePartAsync(product, name);
            await client.AddRateAsync(product, parts[name], CardRate, "2026-01-01");
        }

        var opened = await client.PostAsJsonAsync(
            Orders, new { productId = product, lines = new[] { new { variantId = bag, quantity = 300 } }, dueOn = Due }, Cancel);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        return new Job((await opened.Body()).GetProperty("id").GetGuid(), bag, parts);
    }

    private static async Task<Guid> IssueAsync(HttpClient client, Job job, Guid part, int quantity, string dueOn = Due)
    {
        var issued = await client.PostAsJsonAsync(
            WorkOrders,
            new
            {
                productionOrderId = job.Order,
                partId = part,
                contractorId = (await client.CreateContractorAsync()).Id(),
                quantity,
                dueOn,
                rateKind = "model",
                rate = CardRate,
            },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        return (await issued.Body()).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> PutCountsAsync(HttpClient client, Guid order, int? revision, int? cut, int? ready) =>
        client.PutAsJsonAsync($"{Orders}/{order}/counts", new { revision, cut, ready }, Cancel);

    private static async Task<JsonElement> RecordCountsAsync(HttpClient client, Guid order, int revision, int? cut, int? ready)
    {
        var response = await PutCountsAsync(client, order, revision, cut, ready);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, Guid order)
    {
        var response = await client.GetAsync($"{Orders}/{order}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<string?> FieldCodeAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Body()).GetProperty("errors").EnumerateArray();
        return errors.Single(error => error.GetProperty("field").GetString() == field).GetProperty("code").GetString();
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private sealed record Job(Guid Order, Guid Bag, Dictionary<string, Guid> Parts);

    /// <summary>One outside part's numbers as the answer gives them.</summary>
    private sealed record PartNumbers(int Given, int Left, int Out, int Rework, int Late, int Accepted, int Rejected)
    {
        public static PartNumbers Of(JsonElement part) => new(
            part.GetProperty("given").GetInt32(),
            part.GetProperty("left").GetInt32(),
            part.GetProperty("out").GetInt32(),
            part.GetProperty("rework").GetInt32(),
            part.GetProperty("late").GetInt32(),
            part.GetProperty("accepted").GetInt32(),
            part.GetProperty("rejected").GetInt32());
    }
}

internal static class ProgressJson
{
    public static int Revision(this JsonElement order) => order.GetProperty("revision").GetInt32();
}
