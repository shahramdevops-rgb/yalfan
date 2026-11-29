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
using Yalfan.Domain.Production;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>
/// Pieces brought back and checked the moment they arrive, and a wrong check corrected by a
/// reversal (ADR 0035). The roadmap's check for 2.3: what has come back can never exceed what was
/// issued. Each test issues its own work order, because the tests of a class share one database.
/// </summary>
public sealed class DeliveryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string WorkOrders = "/panel/production/work-orders";

    private const long CardRate = 1_000_000;

    [Fact]
    public async Task A_delivery_is_recorded_with_its_three_counts_and_read_back()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var workOrder = await IssueAsync(client, 100);

        var recorded = await DeliverAsync(client, workOrder, 1, 70, 10, 2);

        Assert.Equal(2, recorded.GetProperty("revision").GetInt32());
        AssertTotals(recorded, accepted: 70, rejected: 2, outstanding: 28, reworkOutstanding: 10);
        var row = Assert.Single(recorded.GetProperty("deliveries").EnumerateArray());
        Assert.Equal(1, row.GetProperty("number").GetInt32());
        Assert.Equal(70, row.GetProperty("accepted").GetInt32());
        Assert.Equal(10, row.GetProperty("rework").GetInt32());
        Assert.Equal(2, row.GetProperty("rejected").GetInt32());
        Assert.Equal(factory.Time.GetUtcNow(), row.GetProperty("recordedAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("reverses").ValueKind);
        Assert.Equal(JsonValueKind.Null, row.GetProperty("reversedBy").ValueKind);
        Assert.Equal(JsonValueKind.Null, row.GetProperty("reason").ValueKind);

        // Read back as saved; what it was issued with is untouched.
        var read = await GetAsync(client, workOrder);
        Assert.Equal(2, read.GetProperty("revision").GetInt32());
        Assert.Equal(100, read.GetProperty("quantity").GetInt32());
        Assert.Equal(CardRate, read.GetProperty("rate").GetInt64());
        AssertTotals(read, accepted: 70, rejected: 2, outstanding: 28, reworkOutstanding: 10);
        Assert.Equal(row.GetProperty("id").GetGuid(), Assert.Single(read.GetProperty("deliveries").EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task What_has_come_back_never_exceeds_what_was_issued()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var workOrder = await IssueAsync(client, 100);
        await DeliverAsync(client, workOrder, 1, 60, 0, 0);
        await DeliverAsync(client, workOrder, 2, 20, 5, 5);

        // Fifteen are still with him, five of them rework: sixteen is one too many.
        var over = await PostDeliveryAsync(client, workOrder, 3, 16, 0, 0);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, over.StatusCode);
        Assert.Equal("production.delivery_over_outstanding", await over.ErrorCode());
        var read = await GetAsync(client, workOrder);
        Assert.Equal(3, read.GetProperty("revision").GetInt32());
        AssertTotals(read, accepted: 80, rejected: 5, outstanding: 15, reworkOutstanding: 5);

        // The rework came back with the rest: every piece is back, and nothing more comes.
        var last = await DeliverAsync(client, workOrder, 3, 14, 0, 1);
        AssertTotals(last, accepted: 94, rejected: 6, outstanding: 0, reworkOutstanding: 0);
        var nothingLeft = await PostDeliveryAsync(client, workOrder, 4, 0, 1, 0);
        Assert.Equal("production.delivery_over_outstanding", await nothingLeft.ErrorCode());
    }

    [Fact]
    public async Task Of_several_deliveries_at_the_same_moment_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var workOrder = await IssueAsync(client, 100);

        // Five pages showing the same revision each count forty: together far more than were given.
        var deliveries = await Task.WhenAll(Enumerable.Range(1, 5).Select(_ =>
            client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/deliveries", new { revision = 1, accepted = 40, rework = 0, rejected = 0 }, Cancel)));

        Assert.Single(deliveries, delivery => delivery.StatusCode == HttpStatusCode.OK);
        foreach (var refused in deliveries.Where(delivery => delivery.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("production.work_order_changed", await refused.ErrorCode());
        }

        var read = await GetAsync(client, workOrder);
        Assert.Equal(2, read.GetProperty("revision").GetInt32());
        Assert.Single(read.GetProperty("deliveries").EnumerateArray());
        AssertTotals(read, accepted: 40, rejected: 0, outstanding: 60, reworkOutstanding: 0);
    }

    [Fact]
    public async Task A_save_from_a_stale_page_is_refused()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var workOrder = await IssueAsync(client, 100);
        var check = DeliveryId(await DeliverAsync(client, workOrder, 1, 10, 0, 0), 0);

        var staleDelivery = await PostDeliveryAsync(client, workOrder, 1, 5, 0, 0);
        Assert.Equal(HttpStatusCode.Conflict, staleDelivery.StatusCode);
        Assert.Equal("production.work_order_changed", await staleDelivery.ErrorCode());

        var staleCorrection = await PostCorrectionAsync(client, workOrder, check, 1, "دلیل", 5, 0, 0);
        Assert.Equal(HttpStatusCode.Conflict, staleCorrection.StatusCode);
        Assert.Equal("production.work_order_changed", await staleCorrection.ErrorCode());

        var read = await GetAsync(client, workOrder);
        Assert.Equal(2, read.GetProperty("revision").GetInt32());
        Assert.Single(read.GetProperty("deliveries").EnumerateArray());
    }

    [Fact]
    public async Task A_wrong_check_is_reversed_and_the_right_counts_entered_and_both_stay_visible()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var workOrder = await IssueAsync(client, 100);
        var wrong = DeliveryId(await DeliverAsync(client, workOrder, 1, 80, 0, 0), 0);
        factory.Time.Advance(TimeSpan.FromMinutes(5));

        var corrected = await CorrectAsync(client, workOrder, wrong, 2, " ۱۰ تا را اشتباه سالم زدم ", 70, 10, 0);

        Assert.Equal(3, corrected.GetProperty("revision").GetInt32());
        AssertTotals(corrected, accepted: 70, rejected: 0, outstanding: 30, reworkOutstanding: 10);
        var rows = corrected.GetProperty("deliveries").EnumerateArray().ToList();
        Assert.Equal([1, 2, 3], rows.Select(row => row.GetProperty("number").GetInt32()));

        Assert.Equal(wrong, rows[0].GetProperty("id").GetGuid());
        Assert.Equal(2, rows[0].GetProperty("reversedBy").GetInt32());

        Assert.Equal(1, rows[1].GetProperty("reverses").GetInt32());
        Assert.Equal("۱۰ تا را اشتباه سالم زدم", rows[1].GetProperty("reason").GetString());
        Assert.Equal(80, rows[1].GetProperty("accepted").GetInt32());
        Assert.Equal(factory.Time.GetUtcNow(), rows[1].GetProperty("recordedAt").GetDateTimeOffset());

        Assert.Equal(70, rows[2].GetProperty("accepted").GetInt32());
        Assert.Equal(10, rows[2].GetProperty("rework").GetInt32());
        Assert.Equal(JsonValueKind.Null, rows[2].GetProperty("reverses").ValueKind);
        Assert.Equal(JsonValueKind.Null, rows[2].GetProperty("reversedBy").ValueKind);

        // Read back the same (the times only to the microsecond the database keeps).
        static string WithoutTimes(JsonElement workOrder) => string.Join('|', workOrder.GetProperty("deliveries").EnumerateArray().Select(row =>
            $"{row.GetProperty("id")} {row.GetProperty("number")} {row.GetProperty("accepted")} {row.GetProperty("rework")} "
            + $"{row.GetProperty("rejected")} {row.GetProperty("reverses")} {row.GetProperty("reversedBy")} {row.GetProperty("reason")}"));
        Assert.Equal(WithoutTimes(corrected), WithoutTimes(await GetAsync(client, workOrder)));
    }

    [Fact]
    public async Task A_check_typed_on_the_wrong_work_order_is_only_taken_back()
    {
        using var client = await factory.CreateClientAsAsync(Role.Owner);
        var workOrder = await IssueAsync(client, 100);
        var wrong = DeliveryId(await DeliverAsync(client, workOrder, 1, 40, 0, 5), 0);

        var corrected = await CorrectAsync(client, workOrder, wrong, 2, "مال برگه‌ی دیگری بود", 0, 0, 0);

        Assert.Equal(2, corrected.GetProperty("deliveries").GetArrayLength());
        AssertTotals(corrected, accepted: 0, rejected: 0, outstanding: 100, reworkOutstanding: 0);
    }

    [Fact]
    public async Task What_cannot_be_recorded_or_corrected_is_refused_by_its_code()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var workOrder = await IssueAsync(client, 100);
        var check = DeliveryId(await DeliverAsync(client, workOrder, 1, 20, 0, 0), 0);
        var othersCheck = DeliveryId(await DeliverAsync(client, await IssueAsync(client, 10), 1, 5, 0, 0), 0);

        async Task Refused(HttpResponseMessage response, HttpStatusCode status, string code)
        {
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, await response.ErrorCode());
        }

        var unknown = Guid.CreateVersion7();
        await Refused(await PostDeliveryAsync(client, unknown, 1, 1, 0, 0), HttpStatusCode.NotFound, "production.work_order_not_found");
        await Refused(await PostCorrectionAsync(client, unknown, check, 1, "دلیل", 1, 0, 0), HttpStatusCode.NotFound, "production.work_order_not_found");
        await Refused(await PostDeliveryAsync(client, workOrder, 2, 0, 0, 0), HttpStatusCode.BadRequest, "production.delivery_empty");
        await Refused(await PostCorrectionAsync(client, workOrder, Guid.CreateVersion7(), 2, "دلیل", 1, 0, 0), HttpStatusCode.NotFound, "production.delivery_not_found");
        await Refused(await PostCorrectionAsync(client, workOrder, othersCheck, 2, "دلیل", 1, 0, 0), HttpStatusCode.NotFound, "production.delivery_not_found");
        await Refused(await PostCorrectionAsync(client, workOrder, check, 2, "دلیل", 101, 0, 0), HttpStatusCode.UnprocessableEntity, "production.delivery_over_outstanding");

        var corrected = await CorrectAsync(client, workOrder, check, 2, "دلیل", 15, 0, 0);
        var reversal = DeliveryId(corrected, 1);
        await Refused(await PostCorrectionAsync(client, workOrder, check, 3, "دلیل", 10, 0, 0), HttpStatusCode.UnprocessableEntity, "production.delivery_reversed");
        await Refused(await PostCorrectionAsync(client, workOrder, reversal, 3, "دلیل", 20, 0, 0), HttpStatusCode.UnprocessableEntity, "production.delivery_reversed");

        // Nothing refused was saved.
        var read = await GetAsync(client, workOrder);
        Assert.Equal(3, read.GetProperty("revision").GetInt32());
        Assert.Equal(3, read.GetProperty("deliveries").GetArrayLength());
        AssertTotals(read, accepted: 15, rejected: 0, outstanding: 85, reworkOutstanding: 0);
    }

    [Fact]
    public async Task Wrong_fields_are_refused_by_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var workOrder = await IssueAsync(client, 100);
        var check = DeliveryId(await DeliverAsync(client, workOrder, 1, 20, 0, 0), 0);

        // Every count is said, zero included: nothing is assumed good.
        var empty = await client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/deliveries", new { }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Superset(new HashSet<string?> { "revision", "accepted", "rework", "rejected" }, await FieldsAsync(empty));

        Assert.Equal("validation.out_of_range", await FieldCodeAsync(await PostDeliveryAsync(client, workOrder, 2, -1, 1, 0), "accepted"));
        Assert.Equal("validation.out_of_range", await FieldCodeAsync(await PostDeliveryAsync(client, workOrder, 2, 0, DeliveryCounts.MaxCount + 1, 0), "rework"));

        var noReason = await client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/deliveries/{check}/correction", new { }, Cancel);
        Assert.Superset(new HashSet<string?> { "revision", "reason", "accepted", "rework", "rejected" }, await FieldsAsync(noReason));
        Assert.Equal("validation.required", await FieldCodeAsync(await PostCorrectionAsync(client, workOrder, check, 2, "  ", 10, 0, 0), "reason"));
        var tooLong = new string('ب', WorkOrderDelivery.ReasonMaxLength + 1);
        Assert.Equal("validation.too_long", await FieldCodeAsync(await PostCorrectionAsync(client, workOrder, check, 2, tooLong, 10, 0, 0), "reason"));
    }

    [Fact]
    public async Task A_closed_order_or_a_switched_off_contractor_does_not_stop_what_comes_back()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await IssueAsync(client, 100, contractor);
        var order = (await GetAsync(client, workOrder)).GetProperty("productionOrder").GetProperty("id").GetGuid();
        var orderRevision = (await (await client.GetAsync($"/panel/production/orders/{order}", Cancel)).Body()).GetProperty("revision").GetInt32();

        var closed = await client.PostAsJsonAsync($"/panel/production/orders/{order}/close", new { revision = orderRevision }, Cancel);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        await client.DeactivateAsync($"{ContractorApi.Contractors}/{contractor}");

        // The pieces are sewn and he is owed for them.
        var check = DeliveryId(await DeliverAsync(client, workOrder, 1, 50, 0, 0), 0);
        var corrected = await CorrectAsync(client, workOrder, check, 2, "دلیل", 45, 5, 0);
        AssertTotals(corrected, accepted: 45, rejected: 0, outstanding: 55, reworkOutstanding: 5);
    }

    [Fact]
    public async Task Every_staff_role_records_a_delivery_and_only_the_owner_and_the_manager_correct()
    {
        foreach (var role in new[] { Role.Owner, Role.Manager, Role.Operator })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var workOrder = await IssueAsync(staff, 10);
            var check = DeliveryId(await DeliverAsync(staff, workOrder, 1, 5, 0, 0), 0);

            var correction = await PostCorrectionAsync(staff, workOrder, check, 2, "دلیل", 4, 0, 0);
            if (role == Role.Operator)
            {
                Assert.Equal(HttpStatusCode.Forbidden, correction.StatusCode);
                Assert.Equal("request.forbidden", await correction.ErrorCode());
                Assert.Single((await GetAsync(staff, workOrder)).GetProperty("deliveries").EnumerateArray());
            }
            else
            {
                Assert.Equal(HttpStatusCode.OK, correction.StatusCode);
            }
        }

        using var anonymous = factory.CreateBrowserClient();
        var id = Guid.CreateVersion7();
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostDeliveryAsync(anonymous, id, 1, 1, 0, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostCorrectionAsync(anonymous, id, id, 1, "دلیل", 1, 0, 0)).StatusCode);
    }

    [Theory]
    [InlineData("update work_order_deliveries set accepted = accepted + 1")]
    [InlineData("update work_order_deliveries set recorded_at = now()")]
    [InlineData("delete from work_order_deliveries")]
    [InlineData("truncate work_order_deliveries")]
    public async Task The_database_refuses_to_change_or_delete_a_delivery(string sql)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var workOrder = await IssueAsync(client, 100);
        await DeliverAsync(client, workOrder, 1, 30, 0, 0);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));

        Assert.StartsWith("work_order_deliveries", exception.MessageText, StringComparison.Ordinal);
        AssertTotals(await GetAsync(client, workOrder), accepted: 30, rejected: 0, outstanding: 70, reworkOutstanding: 0);
    }

    [Fact]
    public async Task The_database_refuses_a_reversal_that_does_not_take_back_one_check_of_its_work_order_once()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var workOrder = await IssueAsync(client, 100);
        var check = DeliveryId(await DeliverAsync(client, workOrder, 1, 30, 0, 0), 0);
        var otherWorkOrder = await IssueAsync(client, 100);
        var reversed = DeliveryId(await DeliverAsync(client, otherWorkOrder, 1, 20, 0, 0), 0);
        var reversal = DeliveryId(await CorrectAsync(client, otherWorkOrder, reversed, 2, "دلیل", 0, 0, 0), 1);

        Task Reverse(Guid ofWorkOrder, Guid takesBack, int accepted) => ExecuteAsync(
            "insert into work_order_deliveries (id, work_order_id, number, accepted, rework, rejected, recorded_at, reverses_id, reason) "
            + "values (gen_random_uuid(), @workOrder, 9, @accepted, 0, 0, now(), @takesBack, 'دلیل')",
            ("workOrder", ofWorkOrder),
            ("accepted", accepted),
            ("takesBack", takesBack));

        foreach (var refused in new Func<Task>[]
        {
            () => Reverse(workOrder, check, 29),           // not the check's counts
            () => Reverse(workOrder, reversed, 20),        // another work order's check
            () => Reverse(otherWorkOrder, reversed, 20),   // a check already taken back
            () => Reverse(otherWorkOrder, reversal, 20),   // a reversal
            () => Reverse(workOrder, Guid.CreateVersion7(), 30),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(refused);
            Assert.StartsWith("work_order_deliveries: a reversal", exception.MessageText, StringComparison.Ordinal);
        }

        // The one right reversal passes the trigger.
        await Reverse(workOrder, check, 30);
    }

    [Fact]
    public async Task Deliveries_and_corrections_are_audited_with_who_checked()
    {
        using var client = factory.CreateBrowserClient();
        var manager = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Manager));
        var workOrder = await IssueAsync(client, 100);

        var check = DeliveryId(await DeliverAsync(client, workOrder, 1, 70, 10, 2), 0);
        var reversal = DeliveryId(await CorrectAsync(client, workOrder, check, 2, "دلیل", 72, 8, 0), 1);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var checkEntry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "work_order_deliveries" && e.EntityId == check.ToString(), Cancel);
        Assert.Equal(AuditAction.Created, checkEntry.Action);
        Assert.Equal(manager.User.Id, checkEntry.UserId);
        using (var changes = JsonDocument.Parse(checkEntry.Changes))
        {
            Assert.Equal(workOrder, changes.RootElement.GetProperty("workOrderId").GetProperty("new").GetGuid());
            Assert.Equal(70, changes.RootElement.GetProperty("accepted").GetProperty("new").GetInt32());
            Assert.Equal(10, changes.RootElement.GetProperty("rework").GetProperty("new").GetInt32());
            Assert.Equal(2, changes.RootElement.GetProperty("rejected").GetProperty("new").GetInt32());
        }

        var reversalEntry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "work_order_deliveries" && e.EntityId == reversal.ToString(), Cancel);
        Assert.Equal(manager.User.Id, reversalEntry.UserId);
        using (var changes = JsonDocument.Parse(reversalEntry.Changes))
        {
            Assert.Equal(check, changes.RootElement.GetProperty("reversesId").GetProperty("new").GetGuid());
            Assert.Equal("دلیل", changes.RootElement.GetProperty("reason").GetProperty("new").GetString());
        }

        // The work order's raised revision alone writes no entry: it means nothing to a reader.
        var id = workOrder.ToString();
        Assert.Equal(
            [AuditAction.Created],
            await db.AuditEntries.AsNoTracking().Where(e => e.EntityType == "work_orders" && e.EntityId == id).Select(e => e.Action).ToListAsync(Cancel));
    }

    private static void AssertTotals(JsonElement workOrder, int accepted, int rejected, int outstanding, int reworkOutstanding)
    {
        Assert.Equal(accepted, workOrder.GetProperty("accepted").GetInt32());
        Assert.Equal(rejected, workOrder.GetProperty("rejected").GetInt32());
        Assert.Equal(outstanding, workOrder.GetProperty("outstanding").GetInt32());
        Assert.Equal(reworkOutstanding, workOrder.GetProperty("reworkOutstanding").GetInt32());
    }

    private static Guid DeliveryId(JsonElement workOrder, int index) =>
        workOrder.GetProperty("deliveries")[index].GetProperty("id").GetGuid();

    private static Task<HttpResponseMessage> PostDeliveryAsync(HttpClient client, Guid workOrder, int revision, int accepted, int rework, int rejected) =>
        client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/deliveries", new { revision, accepted, rework, rejected }, Cancel);

    private static Task<HttpResponseMessage> PostCorrectionAsync(
        HttpClient client, Guid workOrder, Guid delivery, int revision, string reason, int accepted, int rework, int rejected) =>
        client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/deliveries/{delivery}/correction", new { revision, reason, accepted, rework, rejected }, Cancel);

    private static async Task<JsonElement> DeliverAsync(HttpClient client, Guid workOrder, int revision, int accepted, int rework, int rejected)
    {
        var response = await PostDeliveryAsync(client, workOrder, revision, accepted, rework, rejected);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<JsonElement> CorrectAsync(
        HttpClient client, Guid workOrder, Guid delivery, int revision, string reason, int accepted, int rework, int rejected)
    {
        var response = await PostCorrectionAsync(client, workOrder, delivery, revision, reason, accepted, rework, rejected);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, Guid workOrder)
    {
        var response = await client.GetAsync($"{WorkOrders}/{workOrder}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<HashSet<string?>> FieldsAsync(HttpResponseMessage response) =>
        (await response.Body()).GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).ToHashSet();

    private static async Task<string?> FieldCodeAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Body()).GetProperty("errors").EnumerateArray();
        return errors.Single(error => error.GetProperty("field").GetString() == field).GetProperty("code").GetString();
    }

    private async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(Cancel);
    }

    /// <summary>
    /// A work order of <paramref name="quantity"/> pieces of a new model's outside part «تنه», at
    /// <see cref="CardRate"/>, from an open order of 250 of its one bag, to a new contractor
    /// unless one is given. Returns its id; its revision is 1.
    /// </summary>
    private static async Task<Guid> IssueAsync(HttpClient client, int quantity, Guid? contractor = null)
    {
        var (product, _) = await client.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کوله"),
            variants = new[] { new { fabricId = await client.CreateFabricAsync(), colourId = await client.CreateColourAsync() } },
        });
        var details = await (await client.GetAsync($"/panel/catalog/products/{product}", Cancel)).Body();
        var bag = details.GetProperty("variants")[0].GetProperty("id").GetGuid();
        var body = await client.AddOutsidePartAsync(product, "تنه");
        await client.AddRateAsync(product, body, CardRate, "2026-01-01");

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
                dueOn = "2099-03-20",
                rateKind = "model",
                rate = CardRate,
            },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        return (await issued.Body()).GetProperty("id").GetGuid();
    }
}
