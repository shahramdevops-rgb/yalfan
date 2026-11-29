using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>
/// Work orders (ADR 0003): one outside part of a production order given to a contractor, at a
/// rate copied when it is issued, which nothing changes afterwards. Each test makes its own model,
/// order and contractors, because the tests of a class share one database.
/// </summary>
public sealed class WorkOrderTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string WorkOrders = "/panel/production/work-orders";
    private const string Orders = "/panel/production/orders";

    /// <summary>Far enough ahead that the fake clock, which only moves forward, never passes it.</summary>
    private const string Due = "2099-03-20";

    /// <summary>The model's rate for its body, from the start of the year: in force on any day the tests run.</summary>
    private const long CardRate = 1_000_000;

    /// <summary>
    /// An issue that loses the race: the order's row moved under it, or it was loaded after the
    /// winner and found too few pieces left.
    /// </summary>
    private static readonly string[] RefusedAtTheSameMoment = ["production.order_changed", "production.quantity_over_remaining"];

    [Fact]
    public async Task A_work_order_is_issued_at_the_models_rate_and_read_back()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var contractor = await client.CreateContractorAsync();

        var issued = await IssueAsync(client, job, contractor.Id(), 120);

        Assert.Equal(1, issued.GetProperty("revision").GetInt32());
        Assert.Equal(120, issued.GetProperty("quantity").GetInt32());
        Assert.Equal(CardRate, issued.GetProperty("rate").GetInt64());
        Assert.Equal(CardRate, issued.GetProperty("modelRate").GetInt64());
        Assert.Equal(Due, issued.GetProperty("dueOn").GetString());
        Assert.Equal(factory.Time.GetUtcNow(), issued.GetProperty("issuedAt").GetDateTimeOffset());
        Assert.Equal(job.Order, issued.GetProperty("productionOrder").GetProperty("id").GetGuid());
        Assert.Equal(job.OrderNumber, issued.GetProperty("productionOrder").GetProperty("number").GetInt32());
        Assert.Equal(job.Product, issued.GetProperty("product").GetProperty("id").GetGuid());
        Assert.Equal(job.Body, issued.GetProperty("part").GetProperty("id").GetGuid());
        Assert.Equal("تنه", issued.GetProperty("part").GetProperty("name").GetString());
        Assert.Equal(contractor.Id(), issued.GetProperty("contractor").GetProperty("id").GetGuid());
        Assert.Equal(contractor.GetProperty("fullName").GetString(), issued.GetProperty("contractor").GetProperty("fullName").GetString());

        // Read back as saved (the time only to the microsecond the database keeps).
        var read = await GetAsync(client, Id(issued));
        Assert.Equal(issued.GetProperty("number").GetInt32(), read.GetProperty("number").GetInt32());
        Assert.Equal(issued.GetProperty("part").ToString(), read.GetProperty("part").ToString());
        Assert.Equal(CardRate, read.GetProperty("rate").GetInt64());
        var issuedAt = issued.GetProperty("issuedAt").GetDateTimeOffset() - read.GetProperty("issuedAt").GetDateTimeOffset();
        Assert.True(issuedAt.Duration() < TimeSpan.FromMicroseconds(1));

        // The next work order takes the next number.
        var next = await IssueAsync(client, job, contractor.Id(), 10);
        Assert.Equal(issued.GetProperty("number").GetInt32() + 1, next.GetProperty("number").GetInt32());
    }

    [Fact]
    public async Task Changing_the_rate_card_afterwards_does_not_change_an_issued_work_order()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var job = await NewJobAsync(client);
        var contractor = await client.CreateContractorAsync();
        var atModelRate = Id(await IssueAsync(client, job, contractor.Id(), 100));
        var atOtherRate = Id(await IssueAsync(client, job, contractor.Id(), 50, "other", 1_100_000));

        // The model's rate corrected for the same start date, then raised from a later one.
        await client.AddRateAsync(job.Product, job.Body, 1_200_000, "2026-01-01");
        await client.AddRateAsync(job.Product, job.Body, 1_500_000, "2026-02-01");

        var first = await GetAsync(client, atModelRate);
        Assert.Equal(CardRate, first.GetProperty("rate").GetInt64());
        Assert.Equal(CardRate, first.GetProperty("modelRate").GetInt64());
        var second = await GetAsync(client, atOtherRate);
        Assert.Equal(1_100_000, second.GetProperty("rate").GetInt64());
        Assert.Equal(CardRate, second.GetProperty("modelRate").GetInt64());

        // A work order issued now copies the rate in force now.
        var now = await IssueAsync(client, job, contractor.Id(), 10, rate: 1_500_000);
        Assert.Equal(1_500_000, now.GetProperty("rate").GetInt64());
    }

    [Fact]
    public async Task Another_rate_is_for_that_work_order_only()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var contractor = await client.CreateContractorAsync();

        var other = await IssueAsync(client, job, contractor.Id(), 40, "other", 1_150_000);
        Assert.Equal(1_150_000, other.GetProperty("rate").GetInt64());
        Assert.Equal(CardRate, other.GetProperty("modelRate").GetInt64());

        // The rate card is not touched, and the next work order is at the model's rate again.
        var rates = await (await client.GetAsync($"/panel/production/rates?productId={job.Product}", Cancel)).Body();
        var body = rates.GetProperty("parts").EnumerateArray().Single(p => p.GetProperty("part").GetProperty("id").GetGuid() == job.Body);
        Assert.Equal(CardRate, body.GetProperty("amount").GetInt64());
        Assert.Equal(CardRate, (await IssueAsync(client, job, contractor.Id(), 10)).GetProperty("rate").GetInt64());
    }

    [Fact]
    public async Task A_models_rate_changed_since_the_page_showed_it_is_refused_and_nothing_is_issued()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var contractor = await client.CreateContractorAsync();

        // The page showed 1,000,000; someone corrected the rate meanwhile.
        await client.AddRateAsync(job.Product, job.Body, 900_000, "2026-01-01");
        var refused = await client.PostAsJsonAsync(WorkOrders, IssueBody(job, contractor.Id(), 10, "model", CardRate), Cancel);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("production.rate_changed", await refused.ErrorCode());
        var issuing = await IssuingAsync(client, job, contractor.Id());
        Assert.Equal(250, issuing.GetProperty("piecesLeft").GetInt32());
        Assert.Equal(900_000, issuing.GetProperty("modelRate").GetProperty("amount").GetInt64());
    }

    [Fact]
    public async Task No_more_pieces_of_a_part_are_given_out_than_the_order_has()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var contractor = await client.CreateContractorAsync();
        var handle = await client.AddOutsidePartAsync(job.Product, "دسته");
        await client.AddRateAsync(job.Product, handle, 500_000, "2026-01-01");

        await IssueAsync(client, job, contractor.Id(), 200);
        var over = await client.PostAsJsonAsync(WorkOrders, IssueBody(job, contractor.Id(), 51), Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, over.StatusCode);
        Assert.Equal("production.quantity_over_remaining", await over.ErrorCode());

        await IssueAsync(client, job, contractor.Id(), 50);
        Assert.Equal(0, (await IssuingAsync(client, job, contractor.Id())).GetProperty("piecesLeft").GetInt32());

        // Every part is sewn on every piece: the handle still has the whole order to give out.
        var handleJob = job with { Body = handle };
        Assert.Equal(250, (await IssuingAsync(client, handleJob, contractor.Id())).GetProperty("piecesLeft").GetInt32());
        await IssueAsync(client, handleJob, contractor.Id(), 250, rate: 500_000);
    }

    [Fact]
    public async Task Of_several_issues_at_the_same_moment_none_gives_out_more_than_the_order_has()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var contractor = await client.CreateContractorAsync();

        var issues = await Task.WhenAll(Enumerable.Range(1, 5).Select(_ =>
            client.PostAsJsonAsync(WorkOrders, IssueBody(job, contractor.Id(), 100), Cancel)));

        var kept = issues.Where(issue => issue.StatusCode == HttpStatusCode.OK).ToList();
        Assert.InRange(kept.Count, 1, 2);
        foreach (var refused in issues.Except(kept))
        {
            Assert.Contains(await refused.ErrorCode(), RefusedAtTheSameMoment);
        }

        Assert.Equal(250 - (100 * kept.Count), (await IssuingAsync(client, job, contractor.Id())).GetProperty("piecesLeft").GetInt32());
    }

    [Fact]
    public async Task A_started_order_keeps_its_bags_but_its_due_date_may_change()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var contractor = await client.CreateContractorAsync();
        Assert.False((await GetOrderAsync(client, job.Order)).GetProperty("isStarted").GetBoolean());

        await IssueAsync(client, job, contractor.Id(), 10);

        // Issuing moved the order's revision: a page loaded before it is stale.
        var order = await GetOrderAsync(client, job.Order);
        Assert.True(order.GetProperty("isStarted").GetBoolean());
        Assert.Equal(2, order.GetProperty("revision").GetInt32());
        var stale = await client.PutAsJsonAsync($"{Orders}/{job.Order}", new { revision = 1, lines = job.Lines(150, 100), dueOn = Due }, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("production.order_changed", await stale.ErrorCode());

        var fewer = await client.PutAsJsonAsync($"{Orders}/{job.Order}", new { revision = 2, lines = job.Lines(140, 100), dueOn = (string?)null }, Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fewer.StatusCode);
        Assert.Equal("production.order_started", await fewer.ErrorCode());

        var moved = await client.PutAsJsonAsync($"{Orders}/{job.Order}", new { revision = 2, lines = job.Lines(150, 100), dueOn = Due }, Cancel);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(Due, (await moved.Body()).GetProperty("dueOn").GetString());
    }

    [Fact]
    public async Task What_cannot_be_given_out_is_refused_by_its_code()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var contractor = (await client.CreateContractorAsync()).Id();

        async Task Refused(object body, HttpStatusCode status, string code)
        {
            var response = await client.PostAsJsonAsync(WorkOrders, body, Cancel);
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, await response.ErrorCode());
        }

        await Refused(IssueBody(job with { Order = Guid.CreateVersion7() }, contractor, 10), HttpStatusCode.NotFound, "production.order_not_found");

        var other = await NewJobAsync(client);
        await Refused(IssueBody(job with { Body = other.Body }, contractor, 10), HttpStatusCode.NotFound, "production.part_not_found");

        var ironing = (await client.PartsOfAsync(job.Product)).First(p => p.GetProperty("place").GetString() == "inside").GetProperty("id").GetGuid();
        await Refused(IssueBody(job with { Body = ironing }, contractor, 10), HttpStatusCode.UnprocessableEntity, "production.part_inside");

        var pocket = await client.AddOutsidePartAsync(job.Product, "جیب عقب");
        await Refused(IssueBody(job with { Body = pocket }, contractor, 10), HttpStatusCode.UnprocessableEntity, "production.part_rate_missing");

        var strap = await client.AddOutsidePartAsync(job.Product, "بند");
        await client.AddRateAsync(job.Product, strap, 300_000, "2026-01-01");
        await client.DeactivateAsync($"/panel/production/products/{job.Product}/parts/{strap}");
        await Refused(IssueBody(job with { Body = strap }, contractor, 10, rate: 300_000), HttpStatusCode.UnprocessableEntity, "production.part_inactive");

        await Refused(IssueBody(job, Guid.CreateVersion7(), 10), HttpStatusCode.NotFound, "production.contractor_not_found");

        var packer = await client.CreateContractorAsync(stageIds: [await client.SeededStageAsync("بسته‌بندی")]);
        await Refused(IssueBody(job, packer.Id(), 10), HttpStatusCode.UnprocessableEntity, "production.contractor_stage_missing");

        var gone = (await client.CreateContractorAsync()).Id();
        await client.DeactivateAsync($"{ContractorApi.Contractors}/{gone}");
        await Refused(IssueBody(job, gone, 10), HttpStatusCode.UnprocessableEntity, "production.contractor_inactive");

        await Refused(IssueBody(job, contractor, 10, dueOn: "2000-01-01"), HttpStatusCode.BadRequest, "production.due_date_past");

        var closed = await client.PostAsJsonAsync($"{Orders}/{job.Order}/close", new { revision = 1 }, Cancel);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        await Refused(IssueBody(job, contractor, 10), HttpStatusCode.UnprocessableEntity, "production.order_closed");

        // Nothing was issued from the order.
        Assert.False((await GetOrderAsync(client, job.Order)).GetProperty("isStarted").GetBoolean());
    }

    [Fact]
    public async Task A_deactivated_model_or_kind_of_work_does_not_stop_an_open_order()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var stage = await client.CreateStageAsync(CatalogApi.UniqueName("سراجی"));
        var leather = await client.AddPartAsync(job.Product, "چرم", "outside", stage);
        var leatherPart = leather.Single(p => p.GetProperty("name").GetString() == "چرم").GetProperty("id").GetGuid();
        await client.AddRateAsync(job.Product, leatherPart, 700_000, "2026-01-01");
        var contractor = await client.CreateContractorAsync(stageIds: [stage, await client.SeededStageAsync("دوخت")]);

        await client.DeactivateAsync($"/panel/production/stages/{stage}");
        await client.DeactivateAsync($"/panel/catalog/products/{job.Product}");

        await IssueAsync(client, job, contractor.Id(), 10);
        await IssueAsync(client, job with { Body = leatherPart }, contractor.Id(), 10, rate: 700_000);
    }

    [Fact]
    public async Task Wrong_fields_are_refused_by_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var contractor = (await client.CreateContractorAsync()).Id();

        var empty = await client.PostAsJsonAsync(WorkOrders, new { }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var fields = (await empty.Body()).GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).ToHashSet();
        Assert.Superset(new HashSet<string?> { "productionOrderId", "partId", "contractorId", "quantity", "dueOn", "rateKind", "rate" }, fields);

        Assert.Equal("validation.too_small", await FieldCodeAsync(
            await client.PostAsJsonAsync(WorkOrders, IssueBody(job, contractor, 0), Cancel), "quantity"));
        Assert.Equal("validation.too_small", await FieldCodeAsync(
            await client.PostAsJsonAsync(WorkOrders, IssueBody(job, contractor, 10, "other", 0), Cancel), "rate"));

        var unknownKind = await client.PostAsJsonAsync(WorkOrders, IssueBody(job, contractor, 10, "card"), Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, unknownKind.StatusCode);
    }

    [Fact]
    public async Task The_issuing_read_shows_the_rates_given_before_to_him_and_to_the_others()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var ali = (await client.CreateContractorAsync()).Id();
        var reza = (await client.CreateContractorAsync()).Id();
        var hasan = (await client.CreateContractorAsync()).Id();

        var nothingYet = await IssuingAsync(client, job, ali);
        Assert.Equal(250, nothingYet.GetProperty("piecesLeft").GetInt32());
        Assert.Equal(CardRate, nothingYet.GetProperty("modelRate").GetProperty("amount").GetInt64());
        Assert.Equal("2026-01-01", nothingYet.GetProperty("modelRate").GetProperty("startsOn").GetString());
        Assert.Equal(JsonValueKind.Null, nothingYet.GetProperty("lastToContractor").ValueKind);
        Assert.Empty(nothingYet.GetProperty("lastToOthers").EnumerateArray());

        await IssueAsync(client, job, ali, 10);
        factory.Time.Advance(TimeSpan.FromMinutes(1));
        var toReza = await IssueAsync(client, job, reza, 10, "other", 1_100_000);
        factory.Time.Advance(TimeSpan.FromMinutes(1));
        var aliAgain = await IssueAsync(client, job, ali, 10, "other", 1_050_000);

        // Another order of the same model counts too: the rate belongs to the part.
        var secondOrder = await OpenOrderAsync(client, job.Product, job.Bags);
        var forAli = await IssuingAsync(client, job with { Order = secondOrder.Id }, ali);
        Assert.Equal(250, forAli.GetProperty("piecesLeft").GetInt32());
        var his = forAli.GetProperty("lastToContractor");
        Assert.Equal(Id(aliAgain), his.GetProperty("workOrderId").GetGuid());
        Assert.Equal(aliAgain.GetProperty("number").GetInt32(), his.GetProperty("workOrderNumber").GetInt32());
        Assert.Equal(1_050_000, his.GetProperty("rate").GetInt64());
        Assert.Equal(reza, Assert.Single(forAli.GetProperty("lastToOthers").EnumerateArray()).GetProperty("contractor").GetProperty("id").GetGuid());

        var forHasan = await IssuingAsync(client, job, hasan);
        Assert.Equal(JsonValueKind.Null, forHasan.GetProperty("lastToContractor").ValueKind);
        var others = forHasan.GetProperty("lastToOthers").EnumerateArray().ToList();
        Assert.Equal([Id(aliAgain), Id(toReza)], others.Select(o => o.GetProperty("workOrderId").GetGuid()));
        Assert.Equal([1_050_000L, 1_100_000L], others.Select(o => o.GetProperty("rate").GetInt64()));
    }

    [Fact]
    public async Task The_issuing_read_refuses_an_inside_part_or_an_unknown_contractor()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var ironing = (await client.PartsOfAsync(job.Product)).First(p => p.GetProperty("place").GetString() == "inside").GetProperty("id").GetGuid();
        var contractor = (await client.CreateContractorAsync()).Id();

        var inside = await client.GetAsync($"{Orders}/{job.Order}/issuing?partId={ironing}&contractorId={contractor}", Cancel);
        Assert.Equal("production.part_inside", await inside.ErrorCode());

        var unknown = await client.GetAsync($"{Orders}/{job.Order}/issuing?partId={job.Body}&contractorId={Guid.CreateVersion7()}", Cancel);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("production.contractor_not_found", await unknown.ErrorCode());

        var missing = await client.GetAsync($"{Orders}/{job.Order}/issuing", Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Theory]
    [InlineData("update work_orders set rate = 1")]
    [InlineData("update work_orders set model_rate = 1")]
    [InlineData("update work_orders set quantity = 1")]
    [InlineData("update work_orders set contractor_id = gen_random_uuid()")]
    [InlineData("update work_orders set issued_at = now()")]
    [InlineData("delete from work_orders")]

    // A plain TRUNCATE is refused by PostgreSQL itself since deliveries point at work orders
    // (2.3); CASCADE gets past that, so it shows the trigger refusing it.
    [InlineData("truncate work_orders cascade")]
    public async Task The_database_refuses_to_change_what_a_work_order_was_issued_with(string sql)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var id = Id(await IssueAsync(client, job, (await client.CreateContractorAsync()).Id(), 10));

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
        Assert.StartsWith("work_orders", exception.MessageText, StringComparison.Ordinal);
        var read = await GetAsync(client, id);
        Assert.Equal(CardRate, read.GetProperty("rate").GetInt64());
        Assert.Equal(10, read.GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task The_database_lets_a_later_step_change_the_revision_and_the_due_date()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var id = Id(await IssueAsync(client, job, (await client.CreateContractorAsync()).Id(), 10));

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(
            "update work_orders set revision = revision + 1, due_on = due_on + 3 where id = @id", connection);
        command.Parameters.AddWithValue("id", id);

        Assert.Equal(1, await command.ExecuteNonQueryAsync(Cancel));
        Assert.Equal(2, (await GetAsync(client, id)).GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task Issuing_is_audited_with_both_rates_in_rial()
    {
        using var client = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var job = await NewJobAsync(client);
        var contractor = (await client.CreateContractorAsync()).Id();

        var id = Id(await IssueAsync(client, job, contractor, 30, "other", 1_200_000));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "work_orders" && e.EntityId == id.ToString(), Cancel);
        Assert.Equal(AuditAction.Created, entry.Action);
        Assert.Equal(session.User.Id, entry.UserId);
        using var changes = JsonDocument.Parse(entry.Changes);
        Assert.Equal(contractor, changes.RootElement.GetProperty("contractorId").GetProperty("new").GetGuid());
        Assert.Equal(30, changes.RootElement.GetProperty("quantity").GetProperty("new").GetInt32());
        Assert.Equal(1_200_000, changes.RootElement.GetProperty("rate").GetProperty("new").GetInt64());
        Assert.Equal("IRR", changes.RootElement.GetProperty("rateCurrency").GetProperty("new").GetString());
        Assert.Equal(CardRate, changes.RootElement.GetProperty("modelRate").GetProperty("new").GetInt64());
        Assert.Equal("IRR", changes.RootElement.GetProperty("modelRateCurrency").GetProperty("new").GetString());
        Assert.False(changes.RootElement.TryGetProperty("revision", out _));

        // The order's raised revision alone writes no entry: it means nothing to a reader.
        var orderId = job.Order.ToString();
        Assert.Equal(
            [AuditAction.Created],
            await db.AuditEntries.AsNoTracking().Where(e => e.EntityType == "production_orders" && e.EntityId == orderId).Select(e => e.Action).ToListAsync(Cancel));
    }

    [Fact]
    public async Task Every_staff_role_issues_work_and_nobody_else()
    {
        foreach (var role in new[] { Role.Owner, Role.Manager, Role.Operator })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var job = await NewJobAsync(staff);
            var id = Id(await IssueAsync(staff, job, (await staff.CreateContractorAsync()).Id(), 1));
            Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync($"{WorkOrders}/{id}", Cancel)).StatusCode);
        }

        using var anonymous = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(WorkOrders, new { }, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{WorkOrders}/{Guid.CreateVersion7()}", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Orders}/{Guid.CreateVersion7()}/issuing", Cancel)).StatusCode);
    }

    [Fact]
    public async Task An_unknown_work_order_is_not_found()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var response = await client.GetAsync($"{WorkOrders}/{Guid.CreateVersion7()}", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("production.work_order_not_found", await response.ErrorCode());
    }

    private static Guid Id(JsonElement element) => element.GetProperty("id").GetGuid();

    private static object IssueBody(Job job, Guid contractorId, int quantity, string rateKind = "model", long rate = CardRate, string dueOn = Due) =>
        new { productionOrderId = job.Order, partId = job.Body, contractorId, quantity, dueOn, rateKind, rate };

    private static async Task<JsonElement> IssueAsync(HttpClient client, Job job, Guid contractorId, int quantity, string rateKind = "model", long rate = CardRate)
    {
        var response = await client.PostAsJsonAsync(WorkOrders, IssueBody(job, contractorId, quantity, rateKind, rate), Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{WorkOrders}/{id}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<JsonElement> GetOrderAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Orders}/{id}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<JsonElement> IssuingAsync(HttpClient client, Job job, Guid contractorId)
    {
        var response = await client.GetAsync($"{Orders}/{job.Order}/issuing?partId={job.Body}&contractorId={contractorId}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<string?> FieldCodeAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Body()).GetProperty("errors").EnumerateArray();
        return errors.Single(error => error.GetProperty("field").GetString() == field).GetProperty("code").GetString();
    }

    /// <summary>
    /// A model in one fabric and two colours with an outside part «تنه» at <see cref="CardRate"/>
    /// from the start of the year, and an open order of 150 + 100 of its bags.
    /// </summary>
    private static async Task<Job> NewJobAsync(HttpClient client)
    {
        var fabric = await client.CreateFabricAsync();
        var colours = new[] { await client.CreateColourAsync(), await client.CreateColourAsync() };
        var (product, _) = await client.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کوله"),
            variants = colours.Select(colour => new { fabricId = fabric, colourId = colour }).ToArray(),
        });
        var details = await (await client.GetAsync($"/panel/catalog/products/{product}", Cancel)).Body();
        var bags = details.GetProperty("variants").EnumerateArray().Select(variant => variant.GetProperty("id").GetGuid()).ToList();

        var body = await client.AddOutsidePartAsync(product, "تنه");
        await client.AddRateAsync(product, body, CardRate, "2026-01-01");

        var (order, number) = await OpenOrderAsync(client, product, bags);
        return new Job(product, body, order, number, bags);
    }

    private static async Task<(Guid Id, int Number)> OpenOrderAsync(HttpClient client, Guid product, IReadOnlyList<Guid> bags)
    {
        var response = await client.PostAsJsonAsync(
            Orders,
            new { productId = product, lines = new[] { new { variantId = bags[0], quantity = 150 }, new { variantId = bags[1], quantity = 100 } } },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await response.Body();
        return (Id(order), order.GetProperty("number").GetInt32());
    }

    /// <summary>A model, its outside part to give out, an open order of it and the order's two bags.</summary>
    private sealed record Job(Guid Product, Guid Body, Guid Order, int OrderNumber, IReadOnlyList<Guid> Bags)
    {
        public object[] Lines(int first, int second) =>
            [new { variantId = Bags[0], quantity = first }, new { variantId = Bags[1], quantity = second }];
    }
}
