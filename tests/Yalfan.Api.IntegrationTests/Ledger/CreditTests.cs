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
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Ledger;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>
/// «جبران» (task 2.7b, ADR 0041): an entry of its own in the account, adding to what he is owed
/// for his work order that paid him too little, with its reason, recorded by the owner or the
/// manager only. The roadmap's check: an underpaid settled work order is made right in the
/// account, and the entry is taken back like any typed entry. Each test makes its own contractor,
/// because the tests of a class share one database; the clock is moved on between steps whose
/// order a settlement's balance depends on.
/// </summary>
public sealed class CreditTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string WorkOrders = WorkOrderApi.WorkOrders;

    [Fact]
    public async Task An_underpaid_settled_work_order_is_made_right_in_the_account_and_the_credit_is_taken_back_like_any_typed_entry()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();

        // Issued at 100,000 by mistake, where the card says 120,000; settled before anyone saw it.
        var workOrder = await client.IssueWorkOrderAsync(100, 120_000, contractor, otherRate: 100_000);
        await client.RecordDeliveryAsync(workOrder, 1, 90, rejected: 10);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await client.SettleAsync(contractor, workOrder);

        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var credited = await client.RecordCreditAsync(contractor, workOrder, 1_800_000, " نرخ ۱۲۰٬۰۰۰ بود نه ۱۰۰٬۰۰۰ ");

        Assert.Equal(10_800_000, credited.AssertBalanceAddsUp());
        Assert.Equal(1, credited.GetProperty("revision").GetInt32());
        var credit = credited.Entries()[^1];
        Assert.Equal("credit", credit.GetProperty("kind").GetString());
        Assert.Equal(1_800_000, credit.GetProperty("amount").GetInt64());
        Assert.Equal("نرخ ۱۲۰٬۰۰۰ بود نه ۱۰۰٬۰۰۰", credit.GetProperty("reason").GetString());
        Assert.Equal(workOrder, credit.GetProperty("workOrder").GetProperty("id").GetGuid());
        var read = await GetWorkOrderAsync(client, workOrder);
        Assert.Equal(read.GetProperty("number").GetInt32(), credit.GetProperty("workOrder").GetProperty("number").GetInt32());
        Assert.Equal(JsonValueKind.Null, credit.GetProperty("payLine").ValueKind);
        Assert.Equal(JsonValueKind.Null, credit.GetProperty("transfer").ValueKind);

        // The settlement still says what it closed and what the account held at its moment, and the
        // work order is as it was settled: the credit changed nothing on it.
        var settlement = Assert.Single(credited.Settlements());
        Assert.Equal(9_000_000, settlement.GetProperty("work").GetInt64());
        Assert.Equal(9_000_000, settlement.GetProperty("balance").GetInt64());
        Assert.Equal(3, read.GetProperty("revision").GetInt32());
        Assert.Single(read.GetProperty("deliveries").EnumerateArray());

        // Taken back like any typed entry, with why: the balance is as before and both stay.
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var creditId = credit.GetProperty("id").GetGuid();
        var reversed = await client.ReverseEntryAsync(contractor, creditId, "مبلغ را اشتباه زدم");

        Assert.Equal(9_000_000, reversed.AssertBalanceAddsUp());
        Assert.Equal(2, reversed.GetProperty("revision").GetInt32());
        var entries = reversed.Entries();
        Assert.Equal(3, entries.Count);
        var reversal = entries[2];
        Assert.Equal("credit", reversal.GetProperty("kind").GetString());
        Assert.Equal(-1_800_000, reversal.GetProperty("amount").GetInt64());
        Assert.Equal(creditId, reversal.GetProperty("reverses").GetGuid());
        Assert.Equal("مبلغ را اشتباه زدم", reversal.GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Null, reversal.GetProperty("workOrder").ValueKind);
        Assert.Equal(reversal.GetProperty("id").GetGuid(), entries[1].GetProperty("reversedBy").GetGuid());

        // Taken back once; the credit is made again instead.
        var twice = await client.PostReversalAsync(contractor, creditId, 2, "دلیل");
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("ledger.entry_reversed", await twice.ErrorCode());
        Assert.Equal(10_800_000, (await client.RecordCreditAsync(contractor, workOrder, 1_800_000)).AssertBalanceAddsUp());
    }

    [Fact]
    public async Task Good_pieces_typed_as_rejected_on_a_settled_work_order_are_paid_by_a_credit()
    {
        using var client = await factory.CreateClientAsAsync(Role.Owner);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 6, rejected: 4);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await client.SettleAsync(contractor, workOrder);

        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var account = await client.RecordCreditAsync(contractor, workOrder, 100_000, "۲ تکه‌ی سالم رد زده شد");

        Assert.Equal(400_000, account.AssertBalanceAddsUp());
        Assert.Equal(300_000, Assert.Single(account.Settlements()).GetProperty("work").GetInt64());
    }

    [Fact]
    public async Task A_work_order_not_settled_whose_rate_is_wrong_is_credited_too_and_stays_as_it_was()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(20, 120_000, contractor, otherRate: 100_000);
        await client.RecordDeliveryAsync(workOrder, 1, 10);

        var account = await client.RecordCreditAsync(contractor, workOrder, 200_000, "۱۰ تکه، نرخ ۱۲۰٬۰۰۰ بود");

        Assert.Equal(1_200_000, account.AssertBalanceAddsUp());

        // Its counts and its copied rate stay as typed, and the credit moved none of its revision,
        // so the rest comes back at the copied rate, for another credit if the manager wants one.
        var listed = Assert.Single(account.UnsettledWorkOrders());
        Assert.Equal(2, listed.GetProperty("revision").GetInt32());
        Assert.Equal(100_000, listed.GetProperty("rate").GetInt64());
        Assert.Equal(1_000_000, listed.GetProperty("work").GetInt64());
        Assert.Equal(10, listed.GetProperty("outstanding").GetInt32());
        await client.RecordDeliveryAsync(workOrder, 2, 10);
        Assert.Equal(2_200_000, (await client.GetAccountAsync(contractor)).AssertBalanceAddsUp());
    }

    [Fact]
    public async Task A_work_order_not_his_cancelled_or_with_no_piece_back_is_refused_and_nothing_is_recorded()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var someoneElse = (await client.CreateContractorAsync()).Id();

        var untouched = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        var rework = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(rework, 1, 0, rework: 3);
        var moved = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        var movedAway = await client.PostAsJsonAsync(
            $"{WorkOrders}/{moved}/moves",
            new { revision = 1, quantity = 10, contractorId = someoneElse, dueOn = "2099-03-20", rateKind = "model", rate = 50_000 },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, movedAway.StatusCode);
        var cancelled = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync($"{WorkOrders}/{cancelled}/cancellation", new { revision = 1, reason = "اشتباه" }, Cancel)).StatusCode);
        var theirs = await client.IssueWorkOrderAsync(10, 50_000, someoneElse);
        await client.RecordDeliveryAsync(theirs, 1, 10);

        async Task Refused(Guid account, Guid workOrder, HttpStatusCode status, string code)
        {
            var response = await client.PostCreditAsync(account, 0, workOrder, 100_000, "دلیل");
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, await response.ErrorCode());
        }

        await Refused(contractor, untouched, HttpStatusCode.UnprocessableEntity, "production.nothing_came_back");
        await Refused(contractor, rework, HttpStatusCode.UnprocessableEntity, "production.nothing_came_back");
        await Refused(contractor, moved, HttpStatusCode.UnprocessableEntity, "production.nothing_came_back");
        await Refused(contractor, cancelled, HttpStatusCode.UnprocessableEntity, "production.work_order_cancelled");

        // Another contractor's work order is not found, as one that does not exist: a credit goes
        // only to the account of the contractor who did the work.
        await Refused(contractor, theirs, HttpStatusCode.NotFound, "production.work_order_not_found");
        await Refused(contractor, Guid.CreateVersion7(), HttpStatusCode.NotFound, "production.work_order_not_found");
        await Refused(Guid.CreateVersion7(), theirs, HttpStatusCode.NotFound, "ledger.contractor_not_found");

        var account = await client.GetAccountAsync(contractor);
        Assert.Empty(account.Entries());
        Assert.Equal(0, account.GetProperty("revision").GetInt32());
        Assert.Equal(500_000, (await client.GetAccountAsync(someoneElse)).AssertBalanceAddsUp());
    }

    [Fact]
    public async Task A_page_that_did_not_see_the_last_typed_entry_is_refused_and_a_check_does_not_make_it_stale()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(20, 50_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 10);

        // A deduction typed from another page meanwhile.
        await client.RecordDeductionAsync(contractor, 10_000);
        var stale = await client.PostCreditAsync(contractor, 0, workOrder, 100_000, "دلیل");
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("ledger.account_changed", await stale.ErrorCode());

        // A check arriving meanwhile does not: it is not typed in the account (ADR 0039 point 14).
        await client.RecordDeliveryAsync(workOrder, 2, 10);
        var saved = await client.PostCreditAsync(contractor, 1, workOrder, 100_000, "دلیل");
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(1_090_000, (await saved.Body()).AssertBalanceAddsUp());
    }

    [Fact]
    public async Task Of_credits_sent_at_once_from_pages_of_one_revision_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 10);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostCreditAsync(contractor, 0, workOrder, 70_000, "دلیل")));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("ledger.account_changed", await refused.ErrorCode());
        }

        var account = await client.GetAccountAsync(contractor);
        Assert.Equal(570_000, account.AssertBalanceAddsUp());
        Assert.Equal(1, account.GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task Wrong_fields_are_refused_by_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 10);
        var credits = $"{LedgerApi.Accounts}/{contractor}/credits";

        Assert.Equal("ledger.amount_not_positive", await (await client.PostCreditAsync(contractor, 0, workOrder, 0, "دلیل")).FieldCodeAsync("amount"));
        Assert.Equal("ledger.amount_not_positive", await (await client.PostCreditAsync(contractor, 0, workOrder, -5, "دلیل")).FieldCodeAsync("amount"));
        Assert.Equal(
            "ledger.amount_too_large",
            await (await client.PostCreditAsync(contractor, 0, workOrder, LedgerEntry.MaxTypedAmount + 1, "دلیل")).FieldCodeAsync("amount"));
        Assert.Equal("validation.required", await (await client.PostCreditAsync(contractor, 0, workOrder, 100, "  ")).FieldCodeAsync("reason"));
        Assert.Equal(
            "validation.too_long",
            await (await client.PostCreditAsync(contractor, 0, workOrder, 100, new string('ا', LedgerEntry.ReasonMaxLength + 1))).FieldCodeAsync("reason"));
        Assert.Equal("validation.too_small", await (await client.PostCreditAsync(contractor, -1, workOrder, 100, "دلیل")).FieldCodeAsync("revision"));

        // An id of zeros names no work order, as everywhere in the API: not found, never the Domain's guard.
        var zeros = await client.PostCreditAsync(contractor, 0, Guid.Empty, 100, "دلیل");
        Assert.Equal(HttpStatusCode.NotFound, zeros.StatusCode);
        Assert.Equal("production.work_order_not_found", await zeros.ErrorCode());

        foreach (var field in new[] { "revision", "workOrderId", "amount", "reason" })
        {
            Assert.Equal("validation.required", await (await client.PostAsJsonAsync(credits, new { }, Cancel)).FieldCodeAsync(field));
        }

        // Nothing refused was saved.
        Assert.Equal(0, await client.RevisionAsync(contractor));
    }

    [Fact]
    public async Task Only_the_owner_and_the_manager_record_a_credit_and_take_it_back()
    {
        using var operatorClient = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await operatorClient.CreateContractorAsync()).Id();
        var workOrder = await operatorClient.IssueWorkOrderAsync(10, 50_000, contractor);
        await operatorClient.RecordDeliveryAsync(workOrder, 1, 10);

        // The operator reads the account and records payments, but a credit adds to what he is owed.
        Assert.Equal(HttpStatusCode.Forbidden, (await operatorClient.PostCreditAsync(contractor, 0, workOrder, 100, "دلیل")).StatusCode);
        using var anonymous = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostCreditAsync(contractor, 0, workOrder, 100, "دلیل")).StatusCode);

        foreach (var role in new[] { Role.Owner, Role.Manager })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            await staff.RecordCreditAsync(contractor, workOrder, 100_000);
        }

        var account = await operatorClient.GetAccountAsync(contractor);
        var credit = account.LastEntry();
        Assert.Equal(HttpStatusCode.Forbidden, (await operatorClient.PostReversalAsync(contractor, credit, 2, "دلیل")).StatusCode);

        using var owner = await factory.CreateClientAsAsync(Role.Owner);
        Assert.Equal(600_000, (await owner.ReverseEntryAsync(contractor, credit)).AssertBalanceAddsUp());
    }

    [Fact]
    public async Task The_database_refuses_a_credit_without_its_work_order_or_for_a_work_order_it_may_not_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var someoneElse = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 10);
        var untouched = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        var cancelled = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync($"{WorkOrders}/{cancelled}/cancellation", new { revision = 1, reason = "اشتباه" }, Cancel)).StatusCode);
        var theirs = await client.IssueWorkOrderAsync(10, 50_000, someoneElse);
        await client.RecordDeliveryAsync(theirs, 1, 10);

        Task Insert(string kind, long amount, string? reason, Guid? named, int? number = 1) => ExecuteAsync(
            "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, reason, typed_number, work_order_id) "
            + "values (gen_random_uuid(), @contractor, @kind, @amount, 'IRR', now(), @reason, @number, @workOrder)",
            ("contractor", contractor),
            ("kind", kind),
            ("amount", amount),
            ("reason", (object?)reason ?? DBNull.Value),
            ("number", (object?)number ?? DBNull.Value),
            ("workOrder", (object?)named ?? DBNull.Value));

        // Another contractor's work order, a cancelled one, and one with no piece back: by the trigger.
        foreach (var named in new[] { theirs, cancelled, untouched })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => Insert("Credit", 100, "دلیل", named));
            Assert.StartsWith("ledger_entries: a credit names a work order of its contractor", exception.MessageText, StringComparison.Ordinal);
        }

        foreach (var (kind, amount, reason, named, number, constraint) in new (string, long, string?, Guid?, int?, string)[]
        {
            ("Credit", 100, "دلیل", null, 1, "ck_ledger_entries_credit_names_work_order"),      // a credit names its work order
            ("Deduction", -100, "دلیل", workOrder, 1, "ck_ledger_entries_credit_names_work_order"), // and only a credit does
            ("Credit", -100, "دلیل", workOrder, 1, "ck_ledger_entries_sign"),                   // it adds to what he is owed
            ("Credit", 100, null, workOrder, 1, "ck_ledger_entries_reason"),                    // and says what for
            ("Credit", 100, "دلیل", workOrder, null, "ck_ledger_entries_typed_number"),         // typed, so numbered
            ("Credit", LedgerEntry.MaxTypedAmount + 1, "دلیل", workOrder, 1, "ck_ledger_entries_typed_amount"),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => Insert(kind, amount, reason, named, number));
            Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
            Assert.Equal(constraint, exception.ConstraintName);
        }

        // Nothing refused was saved; the one the trigger accepts is.
        Assert.Equal(0, await client.RevisionAsync(contractor));
        await Insert("Credit", 100, "دلیل", workOrder);
        Assert.Equal(500_100, (await client.GetAccountAsync(contractor)).AssertBalanceAddsUp());
    }

    [Fact]
    public async Task A_credit_is_audited_with_its_work_order_and_who_recorded_it()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 10);
        var credit = (await client.RecordCreditAsync(contractor, workOrder, 100_000, "۲ تکه‌ی سالم")).LastEntry();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "ledger_entries" && e.EntityId == credit.ToString(), Cancel);
        Assert.Equal(AuditAction.Created, entry.Action);
        Assert.NotNull(entry.UserId);
        using var changes = JsonDocument.Parse(entry.Changes);
        Assert.Equal("Credit", changes.RootElement.GetProperty("kind").GetProperty("new").GetString());
        Assert.Equal(100_000, changes.RootElement.GetProperty("amount").GetProperty("new").GetInt64());
        Assert.Equal(workOrder, changes.RootElement.GetProperty("workOrderId").GetProperty("new").GetGuid());
        Assert.Equal("۲ تکه‌ی سالم", changes.RootElement.GetProperty("reason").GetProperty("new").GetString());
    }

    [Fact]
    public async Task Rolling_the_migration_back_refuses_while_a_credit_exists()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(cancellationToken: Cancel);

        // A work order with a check, and a credit for it, written as the trigger accepts them.
        await ExecuteOnAsync(
            connectionString,
            """
            INSERT INTO products (id, number, category_id, is_active, created_at) VALUES ('0193a9c0-0000-7000-8000-000000000041', 101, NULL, TRUE, now());
            INSERT INTO product_parts (id, product_id, name, place, position, is_active, stage_id)
            SELECT '0193a9c0-0000-7000-8000-000000000042', '0193a9c0-0000-7000-8000-000000000041', 'تنه', 'Outside', 1, TRUE, id FROM stages ORDER BY position LIMIT 1;
            INSERT INTO production_orders (id, number, product_id, opened_at, revision, status)
            VALUES ('0193a9c0-0000-7000-8000-000000000043', 1, '0193a9c0-0000-7000-8000-000000000041', now(), 1, 'Open');
            INSERT INTO contractors (id, full_name, mobile_number, is_active, created_at)
            VALUES ('0193a9c0-0000-7000-8000-000000000044', 'علی', '09120000041', TRUE, now());
            INSERT INTO work_orders (id, number, production_order_id, part_id, contractor_id, quantity, rate, rate_currency,
                                     model_rate, model_rate_currency, issued_at, due_on, revision)
            VALUES ('0193a9c0-0000-7000-8000-000000000045', 1, '0193a9c0-0000-7000-8000-000000000043', '0193a9c0-0000-7000-8000-000000000042',
                    '0193a9c0-0000-7000-8000-000000000044', 10, 50000, 'IRR', 50000, 'IRR', now(), DATE '2099-03-20', 2);
            INSERT INTO work_order_deliveries (id, work_order_id, number, accepted, rework, rejected, taken_back, recorded_at, reverses_id, reason, moved_to_work_order_id)
            VALUES (gen_random_uuid(), '0193a9c0-0000-7000-8000-000000000045', 1, 0, 0, 10, 0, now(), NULL, NULL, NULL);
            INSERT INTO ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, reason, typed_number, work_order_id)
            VALUES (gen_random_uuid(), '0193a9c0-0000-7000-8000-000000000044', 'Credit', 100000, 'IRR', now(), '۲ تکه‌ی سالم', 1,
                    '0193a9c0-0000-7000-8000-000000000045');
            """);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync("20261130185104_Settlements", Cancel));

        Assert.StartsWith("LedgerCredits cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
        Assert.Equal(1, await db.LedgerEntries.CountAsync(e => e.Kind == LedgerEntryKind.Credit, Cancel));

        // The credits' migration stays; the later ones, rolled back before it refused, may not
        // (AddProductionOrderCounts, task 2.8), so the check names it rather than "none pending".
        Assert.Contains("20261201222027_LedgerCredits", await db.Database.GetAppliedMigrationsAsync(Cancel));
    }

    private static async Task<JsonElement> GetWorkOrderAsync(HttpClient client, Guid workOrder)
    {
        var response = await client.GetAsync($"{WorkOrders}/{workOrder}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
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
