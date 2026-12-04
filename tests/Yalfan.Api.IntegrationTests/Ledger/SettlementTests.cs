using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.Common;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Ledger;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>
/// Settlements (task 2.7, ADR 0040): a contractor's finished work orders closed under one number,
/// with nothing written to the account, their work and the balance at its moment added up from the
/// entries. The roadmap's check: a settled work order cannot be changed; a mistake found later is
/// made right in the account. Each test makes its own contractor, because the tests of a class
/// share one database; the clock is moved on between steps whose order the balance depends on.
/// </summary>
public sealed class SettlementTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string WorkOrders = WorkOrderApi.WorkOrders;

    private const string Due = "2099-03-20";

    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task A_settled_work_order_cannot_be_changed_and_a_mistake_found_later_is_made_right_in_the_account()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var other = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, 120_000, contractor);
        var check = (await client.RecordDeliveryAsync(workOrder, 1, 92, rejected: 8)).DeliveryNumbered(1);

        var listed = Assert.Single((await client.GetAccountAsync(contractor)).UnsettledWorkOrders());
        Assert.True(listed.GetProperty("isSettleable").GetBoolean());
        Assert.Equal(11_040_000, listed.GetProperty("work").GetInt64());

        // What it sews, as its own page names it (task 2.10b): a slip is known by its job.
        var issued = await GetWorkOrderAsync(client, workOrder);
        AssertSameJob(issued, listed);

        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var account = await client.SettleAsync(contractor, workOrder);

        var settlement = Assert.Single(account.Settlements());
        Assert.Equal(11_040_000, settlement.GetProperty("work").GetInt64());
        Assert.Equal(11_040_000, settlement.GetProperty("balance").GetInt64());
        var settled = Assert.Single(settlement.GetProperty("workOrders").EnumerateArray());
        Assert.Equal(workOrder, settled.GetProperty("id").GetGuid());
        Assert.Equal(92, settled.GetProperty("pieces").GetInt32());
        Assert.Equal(120_000, settled.GetProperty("rate").GetInt64());
        AssertSameJob(issued, settled);
        Assert.Empty(account.UnsettledWorkOrders());

        // Nothing is written to the account: the check posted the work when it was saved.
        Assert.Single(account.Entries());
        Assert.Equal(11_040_000, account.AssertBalanceAddsUp());
        Assert.Equal(0, account.GetProperty("revision").GetInt32());

        // The work order names its settlement and takes no change any more, whoever asks.
        var read = await GetWorkOrderAsync(client, workOrder);
        Assert.Equal(settlement.GetProperty("number").GetInt32(), read.GetProperty("settlement").GetProperty("number").GetInt32());
        var revision = read.GetProperty("revision").GetInt32();
        Assert.Equal(3, revision);

        foreach (var refused in new[]
        {
            await client.PostCorrectionAsync(workOrder, check, revision, "۲ تکه‌ی دیگر خراب بود", 90, 0, 10),
            await client.PostDeliveryAsync(workOrder, revision, 1, 0, 0),
            await client.PostAsJsonAsync(
                $"{WorkOrders}/{workOrder}/moves",
                new { revision, quantity = 1, contractorId = other, dueOn = Due, rateKind = "model", rate = 120_000 },
                Cancel),
            await client.PostAsJsonAsync($"{WorkOrders}/{workOrder}/cancellation", new { revision, reason = "اشتباه" }, Cancel),
            await client.PostSettlementAsync(contractor, (workOrder, revision)),
        })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
            Assert.Equal("production.work_order_settled", await refused.ErrorCode());
        }

        var after = await GetWorkOrderAsync(client, workOrder);
        Assert.Equal(3, after.GetProperty("revision").GetInt32());
        Assert.Single(after.GetProperty("deliveries").EnumerateArray());

        // He was paid for two pieces that were bad: the fix is a deduction with its reason, and
        // the settlement still says what the account held at its moment.
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var made = await client.RecordDeductionAsync(contractor, 240_000, "۲ تکه‌ی خراب برگه که سالم زده شد");
        Assert.Equal(10_800_000, made.AssertBalanceAddsUp());
        Assert.Equal(11_040_000, Assert.Single(made.Settlements()).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task A_settlement_closes_any_set_of_finished_work_orders_and_adds_up_their_work_and_the_balance_at_its_moment()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var other = (await client.CreateContractorAsync()).Id();
        await client.RecordTransferAsync(contractor, "advance", 1_000_000, Today);

        var first = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(first, 1, 10);
        var second = await client.IssueWorkOrderAsync(20, 30_000, contractor);
        await client.RecordDeliveryAsync(second, 1, 15, rejected: 5);
        var third = await client.IssueWorkOrderAsync(10, 40_000, contractor);
        await client.RecordDeliveryAsync(third, 1, 6, rework: 2);

        // Neither holds anything to settle, so neither is listed.
        var moved = await client.IssueWorkOrderAsync(10, 40_000, contractor);
        await MoveAsync(client, moved, 1, 10, other, 40_000);
        var cancelled = await client.IssueWorkOrderAsync(10, 40_000, contractor);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"{WorkOrders}/{cancelled}/cancellation", new { revision = 1, reason = "اشتباه" }, Cancel)).StatusCode);

        var account = await client.GetAccountAsync(contractor);
        var listed = account.UnsettledWorkOrders();
        Assert.Equal([first, second, third], listed.Select(w => w.GetProperty("id").GetGuid()));
        foreach (var row in listed)
        {
            // Three models: each row names its own.
            AssertSameJob(await GetWorkOrderAsync(client, row.GetProperty("id").GetGuid()), row);
        }

        Assert.Equal([true, true, false], listed.Select(w => w.GetProperty("isSettleable").GetBoolean()));
        Assert.Equal([500_000L, 450_000L, 240_000L], listed.Select(w => w.GetProperty("work").GetInt64()));
        Assert.Equal(4, listed[2].GetProperty("outstanding").GetInt32());
        Assert.Equal(2, listed[2].GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal(2, account.GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal(190_000, account.AssertBalanceAddsUp());

        // Ticked in any order; read in the order of their numbers.
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var settledAccount = await client.SettleAsync(contractor, second, first);

        var settlement = Assert.Single(settledAccount.Settlements());
        var settled = settlement.GetProperty("workOrders").EnumerateArray().ToList();
        Assert.Equal([first, second], settled.Select(w => w.GetProperty("id").GetGuid()));
        Assert.Equal([10, 15], settled.Select(w => w.GetProperty("pieces").GetInt32()));
        foreach (var row in settled)
        {
            AssertSameJob(await GetWorkOrderAsync(client, row.GetProperty("id").GetGuid()), row);
        }

        Assert.Equal(950_000, settlement.GetProperty("work").GetInt64());

        // The balance is the whole account's: the third's checked work too, less the advance.
        Assert.Equal(190_000, settlement.GetProperty("balance").GetInt64());
        Assert.Equal([third], settledAccount.UnsettledWorkOrders().Select(w => w.GetProperty("id").GetGuid()));
        Assert.Equal(2, settledAccount.GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal(1, settledAccount.GetProperty("revision").GetInt32());

        // Paid afterwards: the settlement still says what the account held at its moment.
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var paid = await client.RecordTransferAsync(contractor, "payment", 190_000, Today);
        Assert.Equal(0, paid.AssertBalanceAddsUp());
        Assert.Equal(190_000, Assert.Single(paid.Settlements()).GetProperty("balance").GetInt64());

        // The rest of the third comes back, two of them fixed; he is switched off, and settled all the same.
        await client.RecordDeliveryAsync(third, 2, 4);
        (await client.PostAsync($"{ContractorApi.Contractors}/{contractor}/deactivate", null, Cancel)).EnsureSuccessStatusCode();
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var last = await client.SettleAsync(contractor, third);

        var settlements = last.Settlements();
        Assert.Equal(2, settlements.Count);
        Assert.True(settlements[1].GetProperty("number").GetInt32() > settlements[0].GetProperty("number").GetInt32());
        Assert.Equal(400_000, settlements[1].GetProperty("work").GetInt64());
        Assert.Equal(160_000, settlements[1].GetProperty("balance").GetInt64());
        Assert.Equal(190_000, settlements[0].GetProperty("balance").GetInt64());
        Assert.Empty(last.UnsettledWorkOrders());
        Assert.Equal(0, last.GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal(160_000, last.AssertBalanceAddsUp());
    }

    [Fact]
    public async Task A_work_order_not_finished_not_his_or_cancelled_is_refused_and_nothing_is_settled()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var someoneElse = (await client.CreateContractorAsync()).Id();

        var finished = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(finished, 1, 10);
        var untouched = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        var rework = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(rework, 1, 9, rework: 1);
        var moved = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await MoveAsync(client, moved, 1, 10, someoneElse, 50_000);
        var cancelled = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"{WorkOrders}/{cancelled}/cancellation", new { revision = 1, reason = "اشتباه" }, Cancel)).StatusCode);
        var theirs = await client.IssueWorkOrderAsync(10, 50_000, someoneElse);
        await client.RecordDeliveryAsync(theirs, 1, 10);

        // Each beside the finished one: one refused refuses the whole settlement.
        async Task Refused((Guid, int) bad, HttpStatusCode status, string code)
        {
            var response = await client.PostSettlementAsync(contractor, (finished, 2), bad);
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, await response.ErrorCode());
        }

        await Refused((untouched, 1), HttpStatusCode.UnprocessableEntity, "production.work_order_outstanding");
        await Refused((rework, 2), HttpStatusCode.UnprocessableEntity, "production.work_order_outstanding");
        await Refused((moved, 2), HttpStatusCode.UnprocessableEntity, "production.nothing_came_back");
        await Refused((cancelled, 2), HttpStatusCode.UnprocessableEntity, "production.work_order_cancelled");
        await Refused((theirs, 2), HttpStatusCode.NotFound, "production.work_order_not_found");
        await Refused((Guid.CreateVersion7(), 1), HttpStatusCode.NotFound, "production.work_order_not_found");

        var nobody = await client.PostSettlementAsync(Guid.CreateVersion7(), (finished, 2));
        Assert.Equal(HttpStatusCode.NotFound, nobody.StatusCode);
        Assert.Equal("ledger.contractor_not_found", await nobody.ErrorCode());

        // Nothing was settled: the finished one is open as it was, and is settled now.
        var account = await client.GetAccountAsync(contractor);
        Assert.Empty(account.Settlements());
        Assert.Equal(2, account.UnsettledWorkOrders().Single(w => w.GetProperty("id").GetGuid() == finished).GetProperty("revision").GetInt32());
        Assert.Single((await client.SettleAsync(contractor, finished)).Settlements());
        Assert.Empty((await client.GetAccountAsync(someoneElse)).Settlements());
    }

    [Fact]
    public async Task A_page_that_did_not_see_a_change_of_a_ticked_work_order_is_refused_and_a_payment_meanwhile_is_not()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var workOrder = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        var check = (await client.RecordDeliveryAsync(workOrder, 1, 10)).DeliveryNumbered(1);
        var page = await client.TickedAsync(contractor, workOrder);

        // The check is corrected from the work order's page meanwhile: its pay is not what the page showed.
        await client.CorrectDeliveryAsync(workOrder, check, 2, "۲ تا خراب بود", 8, rejected: 2);
        var stale = await client.PostSettlementAsync(contractor, page);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("ledger.account_changed", await stale.ErrorCode());
        Assert.Empty((await client.GetAccountAsync(contractor)).Settlements());

        // A payment typed meanwhile does not: nothing ticked changed, and the settlement adds up the account at its save.
        var fresh = await client.TickedAsync(contractor, workOrder);
        await client.RecordTransferAsync(contractor, "payment", 100_000, Today);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var saved = await client.PostSettlementAsync(contractor, fresh);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var settlement = Assert.Single((await saved.Body()).Settlements());
        Assert.Equal(400_000, settlement.GetProperty("work").GetInt64());
        Assert.Equal(300_000, settlement.GetProperty("balance").GetInt64());

        // The same request again, as a second click: settled already, so the page is told to reload.
        var twice = await client.PostSettlementAsync(contractor, fresh);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("ledger.account_changed", await twice.ErrorCode());
        Assert.Single((await client.GetAccountAsync(contractor)).Settlements());
    }

    [Fact]
    public async Task Of_settlements_sent_at_once_from_one_page_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var first = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(first, 1, 10);
        var second = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(second, 1, 10);
        var page = await client.TickedAsync(contractor, first, second);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostSettlementAsync(contractor, page)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("ledger.account_changed", await refused.ErrorCode());
        }

        var account = await client.GetAccountAsync(contractor);
        var settlement = Assert.Single(account.Settlements());
        Assert.Equal(2, settlement.GetProperty("workOrders").GetArrayLength());
        Assert.Empty(account.UnsettledWorkOrders());
    }

    [Fact]
    public async Task Of_a_correction_and_a_settlement_sent_at_once_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        var check = (await client.RecordDeliveryAsync(workOrder, 1, 10)).DeliveryNumbered(1);

        var correction = client.PostCorrectionAsync(workOrder, check, 2, "۲ تا خراب بود", 8, 0, 2);
        var settlement = client.PostSettlementAsync(contractor, (workOrder, 2));
        var responses = await Task.WhenAll(correction, settlement);

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var loser = responses.Single(response => response.StatusCode != HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);

        // Whichever won, the account and the work order agree: settled at 10 good, or corrected and open at 8.
        var account = await client.GetAccountAsync(contractor);
        var read = await GetWorkOrderAsync(client, workOrder);
        if (responses[0].StatusCode == HttpStatusCode.OK)
        {
            Assert.Equal("ledger.account_changed", await loser.ErrorCode());
            Assert.Empty(account.Settlements());
            Assert.Equal(8, read.GetProperty("accepted").GetInt32());
            Assert.Equal(400_000, account.AssertBalanceAddsUp());
        }
        else
        {
            Assert.Equal("production.work_order_changed", await loser.ErrorCode());
            Assert.Equal(10, Assert.Single(Assert.Single(account.Settlements()).GetProperty("workOrders").EnumerateArray()).GetProperty("pieces").GetInt32());
            Assert.Equal(10, read.GetProperty("accepted").GetInt32());
            Assert.Equal(500_000, account.AssertBalanceAddsUp());
        }
    }

    [Fact]
    public async Task Wrong_fields_are_refused_by_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var url = $"{LedgerApi.Accounts}/{contractor}/settlements";
        var workOrder = Guid.CreateVersion7();

        Assert.Equal("validation.required", await (await client.PostAsJsonAsync(url, new { }, Cancel)).FieldCodeAsync("workOrders"));
        Assert.Equal("validation.required", await (await client.PostSettlementAsync(contractor)).FieldCodeAsync("workOrders"));
        Assert.Equal(
            "ledger.work_order_duplicate",
            await (await client.PostSettlementAsync(contractor, (workOrder, 2), (workOrder, 2))).FieldCodeAsync("workOrders"));
        Assert.Equal(
            "validation.invalid",
            await (await client.PostSettlementAsync(
                contractor, Enumerable.Range(0, Settlement.MaxWorkOrders + 1).Select(_ => (Guid.CreateVersion7(), 2)).ToArray())).FieldCodeAsync("workOrders"));
        Assert.Equal(
            "validation.required",
            await (await client.PostAsJsonAsync(url, new { workOrders = new[] { new { revision = 2 } } }, Cancel)).FieldCodeAsync("workOrders[0].id"));
        Assert.Equal(
            "validation.required",
            await (await client.PostAsJsonAsync(url, new { workOrders = new[] { new { id = workOrder } } }, Cancel)).FieldCodeAsync("workOrders[0].revision"));
        Assert.Equal("validation.too_small", await (await client.PostSettlementAsync(contractor, (workOrder, 0))).FieldCodeAsync("workOrders[0].revision"));
        Assert.Equal(
            "validation.required",
            await (await client.PostAsJsonAsync(url, new { workOrders = new object?[] { new { id = workOrder, revision = 2 }, null } }, Cancel)).FieldCodeAsync("workOrders[1]"));

        Assert.Empty((await client.GetAccountAsync(contractor)).Settlements());
    }

    [Fact]
    public async Task Every_staff_role_settles()
    {
        using var operatorClient = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await operatorClient.CreateContractorAsync()).Id();

        foreach (var role in new[] { Role.Owner, Role.Manager, Role.Operator })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var workOrder = await staff.IssueWorkOrderAsync(5, 50_000, contractor);
            await staff.RecordDeliveryAsync(workOrder, 1, 5);
            await staff.SettleAsync(contractor, workOrder);
        }

        Assert.Equal(3, (await operatorClient.GetAccountAsync(contractor)).Settlements().Count);

        using var anonymous = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostSettlementAsync(contractor, (Guid.CreateVersion7(), 2))).StatusCode);
    }

    [Fact]
    public async Task The_database_settles_only_a_finished_work_order_into_its_contractors_settlement_and_never_opens_it_again()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var someoneElse = (await client.CreateContractorAsync()).Id();
        var open = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(open, 1, 8, rework: 2);
        var finished = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(finished, 1, 10);
        var finishedToo = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(finishedToo, 1, 10);
        await client.SettleAsync(contractor, finished);

        var mine = await InsertSettlementAsync(contractor);
        var theirs = await InsertSettlementAsync(someoneElse);

        async Task Refused(string message, string sql, params (string Name, object Value)[] parameters)
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql, parameters));
            Assert.StartsWith(message, exception.MessageText, StringComparison.Ordinal);
        }

        const string Settle = "update work_orders set settlement_id = @settlement where id = @workOrder";
        const string Unfinished = "work_orders: a work order is settled into a settlement of its contractor";
        const string Stays = "work_orders: a settled work order stays in its settlement";

        // Not with pieces still out, and not into another contractor's settlement.
        await Refused(Unfinished, Settle, ("settlement", mine), ("workOrder", open));
        await Refused(Unfinished, Settle, ("settlement", theirs), ("workOrder", finishedToo));

        // A settled work order stays in its settlement, and takes no row: no check, and so no pay line.
        await Refused(Stays, "update work_orders set settlement_id = null where id = @workOrder", ("workOrder", finished));
        await Refused(Stays, Settle, ("settlement", mine), ("workOrder", finished));
        await Refused(
            "work_order_deliveries: a settled work order takes no more rows",
            "insert into work_order_deliveries (id, work_order_id, number, accepted, rework, rejected, taken_back, recorded_at) "
            + "values (gen_random_uuid(), @workOrder, 2, 1, 0, 0, 0, now())",
            ("workOrder", finished));

        // The one written by hand closes nothing: the database cannot ask for a work order, which is
        // set after the settlement is written; the use case does (ADR 0040).
        var account = await client.GetAccountAsync(contractor);
        Assert.Equal([1, 0], account.Settlements().Select(s => s.GetProperty("workOrders").GetArrayLength()));
        Assert.Equal([open, finishedToo], account.UnsettledWorkOrders().Select(w => w.GetProperty("id").GetGuid()));
        Assert.Equal(1_400_000, account.AssertBalanceAddsUp());
    }

    [Theory]
    [InlineData("update settlements set recorded_at = recorded_at - interval '1 day'")]
    [InlineData("update settlements set number = number + 1000")]
    [InlineData("delete from settlements")]
    [InlineData("truncate settlements cascade")]
    public async Task The_database_refuses_to_change_or_delete_a_settlement(string sql)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(5, 50_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 5);
        var number = Assert.Single((await client.SettleAsync(contractor, workOrder)).Settlements()).GetProperty("number").GetInt32();

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));

        Assert.StartsWith("settlements are never changed or deleted", exception.MessageText, StringComparison.Ordinal);
        Assert.Equal(number, Assert.Single((await client.GetAccountAsync(contractor)).Settlements()).GetProperty("number").GetInt32());
    }

    [Fact]
    public async Task A_settlement_and_the_work_orders_it_closes_are_audited()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(5, 50_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 5);
        var settlement = Assert.Single((await client.SettleAsync(contractor, workOrder)).Settlements()).GetProperty("id").GetGuid();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var created = await db.AuditEntries.AsNoTracking()
            .SingleAsync(e => e.EntityType == "settlements" && e.EntityId == settlement.ToString(), Cancel);
        Assert.Equal(AuditAction.Created, created.Action);
        Assert.NotNull(created.UserId);

        var closed = await db.AuditEntries.AsNoTracking()
            .Where(e => e.EntityType == "work_orders" && e.EntityId == workOrder.ToString() && e.Action == AuditAction.Updated)
            .ToListAsync(Cancel);
        using var changes = JsonDocument.Parse(Assert.Single(closed).Changes);
        Assert.Equal(settlement, changes.RootElement.GetProperty("settlementId").GetProperty("new").GetGuid());
        Assert.Equal(created.UserId, closed[0].UserId);
    }

    [Fact]
    public async Task Rolling_the_migration_back_refuses_while_a_settlement_exists()
    {
        var (settledDb, settledConnection) = await NewDatabaseAsync();
        await using (var db = settledDb)
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(cancellationToken: Cancel);
            await ExecuteOnAsync(
                settledConnection,
                """
                INSERT INTO contractors (id, full_name, mobile_number, is_active, created_at) VALUES ('0193a9c0-0000-7000-8000-000000000031', 'علی', '09120000031', TRUE, now());
                INSERT INTO settlements (id, number, contractor_id, recorded_at)
                VALUES (gen_random_uuid(), nextval('settlement_numbers'), '0193a9c0-0000-7000-8000-000000000031', now());
                """);

            var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync("20261130161932_BankTransfers", Cancel));
            Assert.StartsWith("Settlements cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
            Assert.Equal(1, await db.Settlements.CountAsync(Cancel));
        }

        // With none, it rolls back and forward again.
        var (emptyDb, _) = await NewDatabaseAsync();
        await using (var db = emptyDb)
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(cancellationToken: Cancel);
            await migrator.MigrateAsync("20261130161932_BankTransfers", Cancel);
            await migrator.MigrateAsync(cancellationToken: Cancel);
            Assert.Empty(await db.Database.GetPendingMigrationsAsync(Cancel));
        }
    }

    /// <summary>The model and the part the account names for a work order are its own (task 2.10b).</summary>
    private static void AssertSameJob(JsonElement workOrder, JsonElement listed)
    {
        foreach (var field in new[] { "id", "number", "name" })
        {
            Assert.Equal(
                workOrder.GetProperty("product").GetProperty(field).ToString(),
                listed.GetProperty("product").GetProperty(field).ToString());
        }

        Assert.Equal(workOrder.GetProperty("part").GetProperty("id").GetGuid(), listed.GetProperty("part").GetProperty("id").GetGuid());
        Assert.Equal("تنه", listed.GetProperty("part").GetProperty("name").GetString());
    }

    private static async Task<JsonElement> GetWorkOrderAsync(HttpClient client, Guid workOrder)
    {
        var response = await client.GetAsync($"{WorkOrders}/{workOrder}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task MoveAsync(HttpClient client, Guid workOrder, int revision, int quantity, Guid contractorId, long rate)
    {
        var response = await client.PostAsJsonAsync(
            $"{WorkOrders}/{workOrder}/moves", new { revision, quantity, contractorId, dueOn = Due, rateKind = "model", rate }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>A settlement of <paramref name="contractor"/> written by hand, closing no work order yet.</summary>
    private async Task<Guid> InsertSettlementAsync(Guid contractor)
    {
        var id = Guid.CreateVersion7();
        await ExecuteAsync(
            "insert into settlements (id, number, contractor_id, recorded_at) values (@id, nextval('settlement_numbers'), @contractor, now())",
            ("id", id),
            ("contractor", contractor));
        return id;
    }

    /// <summary>A database of its own, empty, with a context on it and its connection string.</summary>
    private static async Task<(AppDbContext Db, string ConnectionString)> NewDatabaseAsync()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        return (new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey })), connectionString);
    }

    private Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters) =>
        ExecuteOnAsync(factory.ConnectionString, sql, parameters);

    private static async Task ExecuteOnAsync(string connectionString, string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(Cancel);
    }
}
