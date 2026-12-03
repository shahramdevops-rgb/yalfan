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
/// Pieces still with a contractor taken back, unpaid (ADR 0036): moved to another contractor on a
/// new work order, or every one of them when a mistaken work order is cancelled. The roadmap's
/// check for 2.3b: the pieces taken back are given out again on the order, and neither the first
/// work order's rate nor its count changes. Each test makes its own model, order and contractors,
/// because the tests of a class share one database.
/// </summary>
public sealed class WorkOrderMoveTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string WorkOrders = "/panel/production/work-orders";
    private const string Orders = "/panel/production/orders";

    /// <summary>Far enough ahead that the fake clock, which only moves forward, never passes it.</summary>
    private const string Due = "2099-03-20";

    private const long CardRate = 1_000_000;

    private const long OtherRate = 1_200_000;

    /// <summary>A move that loses the race: the work order's row moved under it, or the order's.</summary>
    private static readonly string[] RefusedAtTheSameMoment = ["production.work_order_changed", "production.order_changed"];

    [Fact]
    public async Task Work_moved_to_another_is_given_out_again_and_the_first_work_order_keeps_its_count_and_rate()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var ali = (await client.CreateContractorAsync()).Id();
        var reza = await client.CreateContractorAsync();
        var first = Id(await IssueAsync(client, job, ali, 100));
        await DeliverAsync(client, first, 1, 70, 10, 0);
        Assert.Equal(150, (await IssuingAsync(client, job, reza.Id())).GetProperty("piecesLeft").GetInt32());
        factory.Time.Advance(TimeSpan.FromMinutes(5));

        // Fifteen of the thirty still with him: the untouched ones, so his ten rework pieces stay.
        var moved = await MoveAsync(client, first, 2, 15, reza.Id(), "other", OtherRate, "2099-04-01");

        Assert.Equal(3, moved.GetProperty("revision").GetInt32());
        Assert.Equal(100, moved.GetProperty("quantity").GetInt32());
        Assert.Equal(CardRate, moved.GetProperty("rate").GetInt64());
        Assert.Equal(15, moved.GetProperty("takenBack").GetInt32());
        Assert.Equal(15, moved.GetProperty("outstanding").GetInt32());
        Assert.Equal(10, moved.GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal(70, moved.GetProperty("accepted").GetInt32());
        Assert.False(moved.GetProperty("isCancelled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, moved.GetProperty("movedFrom").ValueKind);
        var rows = moved.GetProperty("deliveries").EnumerateArray().ToList();
        Assert.Equal(["check", "move"], rows.Select(row => row.GetProperty("kind").GetString()));
        Assert.Equal(2, rows[1].GetProperty("number").GetInt32());
        Assert.Equal(15, rows[1].GetProperty("takenBack").GetInt32());
        Assert.Equal(0, rows[1].GetProperty("accepted").GetInt32());
        Assert.Equal(factory.Time.GetUtcNow(), rows[1].GetProperty("recordedAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("reason").ValueKind);
        Assert.Equal(JsonValueKind.Null, rows[0].GetProperty("movedTo").ValueKind);
        var movedTo = rows[1].GetProperty("movedTo");
        Assert.Equal(reza.Id(), movedTo.GetProperty("contractor").GetProperty("id").GetGuid());
        Assert.Equal(reza.GetProperty("fullName").GetString(), movedTo.GetProperty("contractor").GetProperty("fullName").GetString());

        // The new work order is the second contractor's, at the rate agreed for him.
        var second = await GetAsync(client, movedTo.GetProperty("id").GetGuid());
        Assert.Equal(movedTo.GetProperty("number").GetInt32(), second.GetProperty("number").GetInt32());
        Assert.Equal(reza.Id(), second.GetProperty("contractor").GetProperty("id").GetGuid());
        Assert.Equal(job.Body, second.GetProperty("part").GetProperty("id").GetGuid());
        Assert.Equal(job.Order, second.GetProperty("productionOrder").GetProperty("id").GetGuid());
        Assert.Equal(15, second.GetProperty("quantity").GetInt32());
        Assert.Equal(OtherRate, second.GetProperty("rate").GetInt64());
        Assert.Equal(CardRate, second.GetProperty("modelRate").GetInt64());
        Assert.Equal("2099-04-01", second.GetProperty("dueOn").GetString());
        Assert.Equal(1, second.GetProperty("revision").GetInt32());
        Assert.Equal(15, second.GetProperty("outstanding").GetInt32());
        Assert.Equal(0, second.GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal(first, second.GetProperty("movedFrom").GetProperty("id").GetGuid());
        Assert.Equal(ali, second.GetProperty("movedFrom").GetProperty("contractor").GetProperty("id").GetGuid());

        // The pieces taken back were given out again: as many are left on the order as before.
        Assert.Equal(150, (await IssuingAsync(client, job, reza.Id())).GetProperty("piecesLeft").GetInt32());

        // What the first was issued with is unchanged in the database too.
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.WorkOrders.AsNoTracking().SingleAsync(w => w.Id == first, Cancel);
        Assert.Equal(100, saved.Quantity);
        Assert.Equal(CardRate, saved.Rate.Amount);
        Assert.Equal(ali, saved.ContractorId);
    }

    [Fact]
    public async Task A_cancelled_work_order_gives_its_pieces_back_to_the_order_and_stays_visible()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var ali = (await client.CreateContractorAsync()).Id();
        var mistaken = Id(await IssueAsync(client, job, ali, 250));
        Assert.Equal(0, (await IssuingAsync(client, job, ali)).GetProperty("piecesLeft").GetInt32());

        var cancelled = await CancelAsync(client, mistaken, 1, "  تعداد را اشتباه نوشتم ");

        Assert.True(cancelled.GetProperty("isCancelled").GetBoolean());
        Assert.Equal(2, cancelled.GetProperty("revision").GetInt32());
        Assert.Equal(250, cancelled.GetProperty("quantity").GetInt32());
        Assert.Equal(250, cancelled.GetProperty("takenBack").GetInt32());
        Assert.Equal(0, cancelled.GetProperty("outstanding").GetInt32());
        var row = Assert.Single(cancelled.GetProperty("deliveries").EnumerateArray());
        Assert.Equal("cancellation", row.GetProperty("kind").GetString());
        Assert.Equal(250, row.GetProperty("takenBack").GetInt32());
        Assert.Equal("تعداد را اشتباه نوشتم", row.GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("movedTo").ValueKind);

        // Read back as it is, and every piece may be given out again.
        Assert.True((await GetAsync(client, mistaken)).GetProperty("isCancelled").GetBoolean());
        Assert.Equal(250, (await IssuingAsync(client, job, ali)).GetProperty("piecesLeft").GetInt32());
        await IssueAsync(client, job, ali, 250);
        Assert.Equal(0, (await IssuingAsync(client, job, ali)).GetProperty("piecesLeft").GetInt32());
    }

    [Fact]
    public async Task A_cancelled_work_orders_rate_is_no_rate_given_before()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var ali = (await client.CreateContractorAsync()).Id();
        var reza = (await client.CreateContractorAsync()).Id();

        // A rate typed wrong, seen at once: the work order is cancelled and issued again.
        var mistyped = await client.PostAsJsonAsync(
            WorkOrders,
            new { productionOrderId = job.Order, partId = job.Body, contractorId = ali, quantity = 10, dueOn = Due, rateKind = "other", rate = 12_000_000 },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, mistyped.StatusCode);
        await CancelAsync(client, Id(await mistyped.Body()), 1, "نرخ را اشتباه نوشتم");

        var issuing = await IssuingAsync(client, job, ali);
        Assert.Equal(JsonValueKind.Null, issuing.GetProperty("lastToContractor").ValueKind);
        Assert.Empty((await IssuingAsync(client, job, reza)).GetProperty("lastToOthers").EnumerateArray());

        // The right one is the rate given before.
        var right = Id(await IssueAsync(client, job, ali, 10));
        var last = (await IssuingAsync(client, job, ali)).GetProperty("lastToContractor");
        Assert.Equal(right, last.GetProperty("workOrderId").GetGuid());
        Assert.Equal(CardRate, last.GetProperty("rate").GetInt64());
    }

    [Fact]
    public async Task An_order_whose_every_work_order_is_cancelled_may_have_its_bags_fixed()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var mistaken = Id(await IssueAsync(client, job, (await client.CreateContractorAsync()).Id(), 100));
        Assert.True((await GetOrderAsync(client, job.Order)).GetProperty("isStarted").GetBoolean());

        await CancelAsync(client, mistaken, 1, "سفارش را اشتباه زدم");

        var order = await GetOrderAsync(client, job.Order);
        Assert.False(order.GetProperty("isStarted").GetBoolean());
        var fixedBags = await client.PutAsJsonAsync(
            $"{Orders}/{job.Order}",
            new { revision = order.GetProperty("revision").GetInt32(), lines = new[] { new { variantId = job.Bag, quantity = 200 } }, dueOn = (string?)null },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, fixedBags.StatusCode);
    }

    [Fact]
    public async Task Of_several_moves_at_the_same_moment_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var first = Id(await IssueAsync(client, job, (await client.CreateContractorAsync()).Id(), 100));
        var others = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            others.Add((await client.CreateContractorAsync()).Id());
        }

        // Five pages showing the same revision each move sixty: together far more than he has.
        var moves = await Task.WhenAll(others.Select(to => PostMoveAsync(client, first, 1, 60, to)));

        Assert.Single(moves, move => move.StatusCode == HttpStatusCode.OK);
        foreach (var refused in moves.Where(move => move.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Contains(await refused.ErrorCode(), RefusedAtTheSameMoment);
        }

        var read = await GetAsync(client, first);
        Assert.Equal(2, read.GetProperty("revision").GetInt32());
        Assert.Single(read.GetProperty("deliveries").EnumerateArray());
        Assert.Equal(40, read.GetProperty("outstanding").GetInt32());
        Assert.Equal(150, (await IssuingAsync(client, job, others[0])).GetProperty("piecesLeft").GetInt32());
    }

    [Fact]
    public async Task A_save_from_a_stale_page_is_refused()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var first = Id(await IssueAsync(client, job, (await client.CreateContractorAsync()).Id(), 100));
        await DeliverAsync(client, first, 1, 10, 0, 0);

        var staleMove = await PostMoveAsync(client, first, 1, 5, (await client.CreateContractorAsync()).Id());
        Assert.Equal(HttpStatusCode.Conflict, staleMove.StatusCode);
        Assert.Equal("production.work_order_changed", await staleMove.ErrorCode());

        var staleCancel = await PostCancelAsync(client, first, 1, "دلیل");
        Assert.Equal(HttpStatusCode.Conflict, staleCancel.StatusCode);
        Assert.Equal("production.work_order_changed", await staleCancel.ErrorCode());

        var read = await GetAsync(client, first);
        Assert.Equal(2, read.GetProperty("revision").GetInt32());
        Assert.Single(read.GetProperty("deliveries").EnumerateArray());
    }

    [Fact]
    public async Task What_cannot_be_moved_is_refused_by_its_code()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var ali = (await client.CreateContractorAsync()).Id();
        var reza = (await client.CreateContractorAsync()).Id();
        var first = Id(await IssueAsync(client, job, ali, 100));
        await DeliverAsync(client, first, 1, 70, 10, 0);

        async Task Refused(Task<HttpResponseMessage> move, HttpStatusCode status, string code)
        {
            var response = await move;
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, await response.ErrorCode());
        }

        await Refused(PostMoveAsync(client, Guid.CreateVersion7(), 1, 5, reza), HttpStatusCode.NotFound, "production.work_order_not_found");
        await Refused(PostMoveAsync(client, first, 2, 31, reza), HttpStatusCode.UnprocessableEntity, "production.take_back_over_outstanding");
        await Refused(PostMoveAsync(client, first, 2, 5, ali), HttpStatusCode.UnprocessableEntity, "production.move_same_contractor");
        await Refused(PostMoveAsync(client, first, 2, 5, Guid.CreateVersion7()), HttpStatusCode.NotFound, "production.contractor_not_found");

        var packer = await client.CreateContractorAsync(stageIds: [await client.SeededStageAsync("بسته‌بندی")]);
        await Refused(PostMoveAsync(client, first, 2, 5, packer.Id()), HttpStatusCode.UnprocessableEntity, "production.contractor_stage_missing");

        var gone = (await client.CreateContractorAsync()).Id();
        await client.DeactivateAsync($"{ContractorApi.Contractors}/{gone}");
        await Refused(PostMoveAsync(client, first, 2, 5, gone), HttpStatusCode.UnprocessableEntity, "production.contractor_inactive");

        await Refused(PostMoveAsync(client, first, 2, 5, reza, rate: OtherRate), HttpStatusCode.Conflict, "production.rate_changed");
        await Refused(PostMoveAsync(client, first, 2, 5, reza, dueOn: "2000-01-01"), HttpStatusCode.BadRequest, "production.due_date_past");

        // Closing means nothing more is given out from the order; it is reopened with one switch.
        // The work order says whether its order is closed, so its page need not ask the API to refuse.
        Assert.False((await GetAsync(client, first)).GetProperty("productionOrder").GetProperty("isClosed").GetBoolean());
        var orderRevision = (await GetOrderAsync(client, job.Order)).GetProperty("revision").GetInt32();
        var closed = await client.PostAsJsonAsync($"{Orders}/{job.Order}/close", new { revision = orderRevision }, Cancel);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        await Refused(PostMoveAsync(client, first, 2, 5, reza), HttpStatusCode.UnprocessableEntity, "production.order_closed");

        // Nothing refused was saved.
        var read = await GetAsync(client, first);
        Assert.True(read.GetProperty("productionOrder").GetProperty("isClosed").GetBoolean());
        Assert.Equal(2, read.GetProperty("revision").GetInt32());
        Assert.Single(read.GetProperty("deliveries").EnumerateArray());
        Assert.Equal(30, read.GetProperty("outstanding").GetInt32());
    }

    [Fact]
    public async Task What_cannot_be_cancelled_is_refused_by_its_code_and_a_cancelled_work_order_takes_nothing_more()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var job = await NewJobAsync(client);
        var ali = (await client.CreateContractorAsync()).Id();
        var reza = (await client.CreateContractorAsync()).Id();

        async Task Refused(Task<HttpResponseMessage> step, HttpStatusCode status, string code)
        {
            var response = await step;
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, await response.ErrorCode());
        }

        await Refused(PostCancelAsync(client, Guid.CreateVersion7(), 1, "دلیل"), HttpStatusCode.NotFound, "production.work_order_not_found");

        // A check that stands: he is owed for it.
        var delivered = Id(await IssueAsync(client, job, ali, 10));
        await DeliverAsync(client, delivered, 1, 0, 1, 0);
        await Refused(PostCancelAsync(client, delivered, 2, "دلیل"), HttpStatusCode.UnprocessableEntity, "production.work_order_delivered");

        // Everything moved already: nothing is left to cancel.
        var allMoved = Id(await IssueAsync(client, job, ali, 10));
        await MoveAsync(client, allMoved, 1, 10, reza);
        await Refused(PostCancelAsync(client, allMoved, 2, "دلیل"), HttpStatusCode.UnprocessableEntity, "production.nothing_outstanding");

        // A cancelled one takes no delivery, correction, move or second cancellation.
        var cancelled = Id(await IssueAsync(client, job, ali, 10));
        var row = Assert.Single((await CancelAsync(client, cancelled, 1, "دلیل")).GetProperty("deliveries").EnumerateArray()).GetProperty("id").GetGuid();
        await Refused(
            client.PostAsJsonAsync($"{WorkOrders}/{cancelled}/deliveries", new { revision = 2, accepted = 1, rework = 0, rejected = 0 }, Cancel),
            HttpStatusCode.UnprocessableEntity,
            "production.work_order_cancelled");
        await Refused(
            client.PostAsJsonAsync($"{WorkOrders}/{cancelled}/deliveries/{row}/correction", new { revision = 2, reason = "دلیل", accepted = 1, rework = 0, rejected = 0 }, Cancel),
            HttpStatusCode.UnprocessableEntity,
            "production.work_order_cancelled");
        await Refused(PostMoveAsync(client, cancelled, 2, 1, reza), HttpStatusCode.UnprocessableEntity, "production.work_order_cancelled");
        await Refused(PostCancelAsync(client, cancelled, 2, "دلیل"), HttpStatusCode.UnprocessableEntity, "production.work_order_cancelled");

        // Pieces taken back are no check to correct.
        var movedRow = (await GetAsync(client, allMoved)).GetProperty("deliveries")[0].GetProperty("id").GetGuid();
        await Refused(
            client.PostAsJsonAsync($"{WorkOrders}/{allMoved}/deliveries/{movedRow}/correction", new { revision = 2, reason = "دلیل", accepted = 1, rework = 0, rejected = 0 }, Cancel),
            HttpStatusCode.NotFound,
            "production.delivery_not_found");
    }

    [Fact]
    public async Task A_closed_order_refuses_a_move_but_not_a_cancellation()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var mistaken = Id(await IssueAsync(client, job, (await client.CreateContractorAsync()).Id(), 100));
        var orderRevision = (await GetOrderAsync(client, job.Order)).GetProperty("revision").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"{Orders}/{job.Order}/close", new { revision = orderRevision }, Cancel)).StatusCode);

        // It gives nothing out.
        var cancelled = await CancelAsync(client, mistaken, 1, "دلیل");
        Assert.True(cancelled.GetProperty("isCancelled").GetBoolean());
    }

    [Fact]
    public async Task Wrong_fields_are_refused_by_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var first = Id(await IssueAsync(client, job, (await client.CreateContractorAsync()).Id(), 100));

        var emptyMove = await client.PostAsJsonAsync($"{WorkOrders}/{first}/moves", new { }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, emptyMove.StatusCode);
        Assert.Superset(new HashSet<string?> { "revision", "quantity", "contractorId", "dueOn", "rateKind", "rate" }, await FieldsAsync(emptyMove));
        Assert.Equal("validation.too_small", await FieldCodeAsync(await PostMoveAsync(client, first, 1, 0, Guid.CreateVersion7()), "quantity"));

        var emptyCancel = await client.PostAsJsonAsync($"{WorkOrders}/{first}/cancellation", new { }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, emptyCancel.StatusCode);
        Assert.Superset(new HashSet<string?> { "revision", "reason" }, await FieldsAsync(emptyCancel));
        Assert.Equal("validation.required", await FieldCodeAsync(await PostCancelAsync(client, first, 1, "  "), "reason"));
        var tooLong = new string('ب', WorkOrderDelivery.ReasonMaxLength + 1);
        Assert.Equal("validation.too_long", await FieldCodeAsync(await PostCancelAsync(client, first, 1, tooLong), "reason"));

        Assert.Equal(1, (await GetAsync(client, first)).GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task Every_staff_role_moves_and_cancels_and_nobody_else()
    {
        foreach (var role in new[] { Role.Owner, Role.Manager, Role.Operator })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var job = await NewJobAsync(staff);
            var ali = (await staff.CreateContractorAsync()).Id();
            await MoveAsync(staff, Id(await IssueAsync(staff, job, ali, 10)), 1, 5, (await staff.CreateContractorAsync()).Id());
            await CancelAsync(staff, Id(await IssueAsync(staff, job, ali, 10)), 1, "دلیل");
        }

        using var anonymous = factory.CreateBrowserClient();
        var id = Guid.CreateVersion7();
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostMoveAsync(anonymous, id, 1, 1, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostCancelAsync(anonymous, id, 1, "دلیل")).StatusCode);
    }

    [Fact]
    public async Task The_database_refuses_a_take_back_that_breaks_its_rules()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var job = await NewJobAsync(client);
        var ali = (await client.CreateContractorAsync()).Id();
        var reza = (await client.CreateContractorAsync()).Id();
        var first = Id(await IssueAsync(client, job, ali, 100));
        var moved = await MoveAsync(client, first, 1, 10, reza);
        var moveRow = moved.GetProperty("deliveries")[0].GetProperty("id").GetGuid();
        var alreadyLinked = moved.GetProperty("deliveries")[0].GetProperty("movedTo").GetProperty("id").GetGuid();

        // Work orders the hand-written moves below may point at, issued without a move.
        var rezas = Id(await IssueAsync(client, job, reza, 20));
        var alis = Id(await IssueAsync(client, job, ali, 20));
        var otherJob = await NewJobAsync(client);
        var otherOrders = Id(await IssueAsync(client, otherJob, reza, 20));

        Task Insert(Guid workOrder, int accepted, int takenBack, Guid? movedTo, Guid? reverses = null, string? reason = null) => ExecuteAsync(
            "insert into work_order_deliveries (id, work_order_id, number, accepted, rework, rejected, recorded_at, reverses_id, reason, taken_back, moved_to_work_order_id) "
            + "values (gen_random_uuid(), @workOrder, 9, @accepted, 0, 0, now(), @reverses, @reason, @takenBack, @movedTo)",
            ("workOrder", workOrder),
            ("accepted", accepted),
            ("reverses", (object?)reverses ?? DBNull.Value),
            ("reason", (object?)reason ?? DBNull.Value),
            ("takenBack", takenBack),
            ("movedTo", (object?)movedTo ?? DBNull.Value));

        // The rows' shapes, by their check constraints; each passes the trigger, which runs first.
        foreach (var malformed in new Func<Task>[]
        {
            () => Insert(first, 1, 20, rezas),                         // a count beside the pieces taken back
            () => Insert(first, 0, 5, null),                           // a cancellation with no reason
            () => Insert(first, 0, 20, rezas, reason: "دلیل"),         // a reason on a move
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(malformed);
            Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        }

        // What only the trigger can see: other rows.
        foreach (var refused in new Func<Task>[]
        {
            () => Insert(first, 20, 0, null, reverses: moveRow, reason: "دلیل"),   // a take-back reversed
            () => Insert(first, 0, 20, otherOrders),                               // another order's work order
            () => Insert(first, 0, 20, alis),                                      // to the one who has them
            () => Insert(first, 0, 19, rezas),                                     // not the pieces it was issued with
            () => Insert(first, 0, 10, alreadyLinked),                             // a work order another move gave pieces to
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(refused);
            Assert.StartsWith("work_order_deliveries: a", exception.MessageText, StringComparison.Ordinal);
        }

        // The one right move passes the trigger; after a cancellation nothing does.
        await Insert(first, 0, 20, rezas);
        var cancelled = Id(await IssueAsync(client, job, ali, 10));
        await CancelAsync(client, cancelled, 1, "دلیل");
        var afterCancel = await Assert.ThrowsAsync<PostgresException>(() => Insert(cancelled, 1, 0, null));
        Assert.StartsWith("work_order_deliveries: a cancelled work order", afterCancel.MessageText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Moves_and_cancellations_are_audited_with_who_did_them()
    {
        using var client = factory.CreateBrowserClient();
        var manager = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Manager));
        var job = await NewJobAsync(client);
        var ali = (await client.CreateContractorAsync()).Id();
        var first = Id(await IssueAsync(client, job, ali, 100));

        var moved = await MoveAsync(client, first, 1, 30, (await client.CreateContractorAsync()).Id());
        var moveRow = moved.GetProperty("deliveries")[0];
        var second = moveRow.GetProperty("movedTo").GetProperty("id").GetGuid();
        var cancelRow = (await CancelAsync(client, first, 2, "دلیل")).GetProperty("deliveries")[1].GetProperty("id").GetGuid();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var moveEntry = await db.AuditEntries.AsNoTracking()
            .SingleAsync(e => e.EntityType == "work_order_deliveries" && e.EntityId == moveRow.GetProperty("id").GetGuid().ToString(), Cancel);
        Assert.Equal(AuditAction.Created, moveEntry.Action);
        Assert.Equal(manager.User.Id, moveEntry.UserId);
        using (var changes = JsonDocument.Parse(moveEntry.Changes))
        {
            Assert.Equal(30, changes.RootElement.GetProperty("takenBack").GetProperty("new").GetInt32());
            Assert.Equal(second, changes.RootElement.GetProperty("movedToWorkOrderId").GetProperty("new").GetGuid());
        }

        var secondEntry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "work_orders" && e.EntityId == second.ToString(), Cancel);
        Assert.Equal(AuditAction.Created, secondEntry.Action);
        Assert.Equal(manager.User.Id, secondEntry.UserId);

        var cancelEntry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "work_order_deliveries" && e.EntityId == cancelRow.ToString(), Cancel);
        Assert.Equal(manager.User.Id, cancelEntry.UserId);
        using (var changes = JsonDocument.Parse(cancelEntry.Changes))
        {
            Assert.Equal(70, changes.RootElement.GetProperty("takenBack").GetProperty("new").GetInt32());
            Assert.Equal("دلیل", changes.RootElement.GetProperty("reason").GetProperty("new").GetString());
        }

        // The first work order's raised revision alone writes no entry.
        var id = first.ToString();
        Assert.Equal(
            [AuditAction.Created],
            await db.AuditEntries.AsNoTracking().Where(e => e.EntityType == "work_orders" && e.EntityId == id).Select(e => e.Action).ToListAsync(Cancel));
    }

    private static Guid Id(JsonElement element) => element.GetProperty("id").GetGuid();

    private static Task<HttpResponseMessage> PostMoveAsync(
        HttpClient client, Guid workOrder, int revision, int quantity, Guid contractorId, string rateKind = "model", long rate = CardRate, string dueOn = Due) =>
        client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/moves", new { revision, quantity, contractorId, dueOn, rateKind, rate }, Cancel);

    private static async Task<JsonElement> MoveAsync(
        HttpClient client, Guid workOrder, int revision, int quantity, Guid contractorId, string rateKind = "model", long rate = CardRate, string dueOn = Due)
    {
        var response = await PostMoveAsync(client, workOrder, revision, quantity, contractorId, rateKind, rate, dueOn);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static Task<HttpResponseMessage> PostCancelAsync(HttpClient client, Guid workOrder, int revision, string reason) =>
        client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/cancellation", new { revision, reason }, Cancel);

    private static async Task<JsonElement> CancelAsync(HttpClient client, Guid workOrder, int revision, string reason)
    {
        var response = await PostCancelAsync(client, workOrder, revision, reason);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task DeliverAsync(HttpClient client, Guid workOrder, int revision, int accepted, int rework, int rejected)
    {
        var response = await client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/deliveries", new { revision, accepted, rework, rejected }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<JsonElement> IssueAsync(HttpClient client, Job job, Guid contractorId, int quantity)
    {
        var response = await client.PostAsJsonAsync(
            WorkOrders,
            new { productionOrderId = job.Order, partId = job.Body, contractorId, quantity, dueOn = Due, rateKind = "model", rate = CardRate },
            Cancel);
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
    /// A model with one bag and an outside part «تنه» at <see cref="CardRate"/> from the start of
    /// the year, and an open order of 250 of its bag.
    /// </summary>
    private static async Task<Job> NewJobAsync(HttpClient client)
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
            Orders,
            new { productId = product, lines = new[] { new { variantId = bag, quantity = 250 } } },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        return new Job(Id(await opened.Body()), body, bag);
    }

    /// <summary>An open order of 250 of one bag, and the model's outside part to give out.</summary>
    private sealed record Job(Guid Order, Guid Body, Guid Bag);
}
