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
/// Pay lines (task 2.5, ADR 0038): each check posts its good pieces × the work order's copied rate
/// to the contractor's account in the same save, and a wrong check's correction takes that back
/// with its reason. The roadmap's check for 2.5: the sample (100 issued, 92 accepted) gives the
/// expected payable. Each test issues its own work order to its own contractor, because the tests
/// of a class share one database.
/// </summary>
public sealed class PayLineTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Accounts = "/panel/ledger/contractors";

    private const long Rate = 120_000;

    [Fact]
    public async Task The_sample_100_issued_92_good_pays_92_pieces_and_the_fixed_rework_when_it_comes_back()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, contractor);
        var workOrderNumber = await NumberAsync(client, workOrder);

        // 92 good, 5 sent back to be fixed, 3 beyond repair: only the good ones are paid.
        var first = await client.RecordDeliveryAsync(workOrder, 1, 92, 5, 3);

        var account = await AccountAsync(client, contractor);
        Assert.Equal(11_040_000, account.GetProperty("balance").GetInt64());
        var entry = Assert.Single(account.GetProperty("entries").EnumerateArray());
        Assert.Equal("work", entry.GetProperty("kind").GetString());
        Assert.Equal(11_040_000, entry.GetProperty("amount").GetInt64());
        // At the check's own moment; PostgreSQL keeps microseconds, the clock ticks of a tenth of one.
        Assert.Equal(
            first.GetProperty("deliveries")[0].GetProperty("recordedAt").GetDateTimeOffset(),
            entry.GetProperty("recordedAt").GetDateTimeOffset(),
            TimeSpan.FromMicroseconds(1));
        AssertPayLine(entry, workOrder, workOrderNumber, delivery: 1, pieces: 92);

        // The five come back fixed: paid now, once. The three rejected are never paid.
        factory.Time.Advance(TimeSpan.FromMinutes(5));
        await client.RecordDeliveryAsync(workOrder, 2, 5, 0, 0);

        account = await AccountAsync(client, contractor);
        Assert.Equal(11_640_000, account.GetProperty("balance").GetInt64());
        var entries = account.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(2, entries.Count);
        Assert.Equal(600_000, entries[1].GetProperty("amount").GetInt64());
        AssertPayLine(entries[1], workOrder, workOrderNumber, delivery: 2, pieces: 5);
    }

    [Fact]
    public async Task A_check_with_no_good_piece_posts_nothing()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, contractor);

        await client.RecordDeliveryAsync(workOrder, 1, 0, 10, 2);

        var account = await AccountAsync(client, contractor);
        Assert.Equal(0, account.GetProperty("balance").GetInt64());
        Assert.Empty(account.GetProperty("entries").EnumerateArray());
    }

    [Fact]
    public async Task The_rate_copied_onto_the_work_order_is_paid_whatever_the_card_says_later()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();

        // Another rate for this contractor, for this work order only.
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, contractor, otherRate: 150_000);
        await client.RecordDeliveryAsync(workOrder, 1, 10);
        Assert.Equal(1_500_000, (await AccountAsync(client, contractor)).GetProperty("balance").GetInt64());

        // The model's rate goes up afterwards: what was issued is paid as issued.
        var details = await (await client.GetAsync($"{WorkOrderApi.WorkOrders}/{workOrder}", Cancel)).Body();
        await client.AddRateAsync(
            details.GetProperty("product").GetProperty("id").GetGuid(), details.GetProperty("part").GetProperty("id").GetGuid(), 999_000, "2026-02-01");
        await client.RecordDeliveryAsync(workOrder, 2, 10);

        Assert.Equal(3_000_000, (await AccountAsync(client, contractor)).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task A_wrong_check_corrected_takes_its_pay_back_with_the_reason_and_pays_the_right_counts()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, contractor);
        var workOrderNumber = await NumberAsync(client, workOrder);
        var wrong = (await client.RecordDeliveryAsync(workOrder, 1, 80)).DeliveryNumbered(1);
        Assert.Equal(9_600_000, (await AccountAsync(client, contractor)).GetProperty("balance").GetInt64());
        factory.Time.Advance(TimeSpan.FromMinutes(5));

        await client.CorrectDeliveryAsync(workOrder, wrong, 2, " ۱۰ تا را اشتباه سالم زدم ", 70, 10);

        var account = await AccountAsync(client, contractor);
        Assert.Equal(8_400_000, account.GetProperty("balance").GetInt64());
        var entries = account.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(3, entries.Count);
        var paid = entries.Single(e => e.GetProperty("payLine").GetProperty("deliveryNumber").GetInt32() == 1);
        var takenBack = entries.Single(e => e.GetProperty("payLine").GetProperty("deliveryNumber").GetInt32() == 2);
        var right = entries.Single(e => e.GetProperty("payLine").GetProperty("deliveryNumber").GetInt32() == 3);

        // Both stay: the wrong pay, and its reversal with the correction's reason.
        Assert.Equal(9_600_000, paid.GetProperty("amount").GetInt64());
        Assert.Equal(takenBack.GetProperty("id").GetGuid(), paid.GetProperty("reversedBy").GetGuid());
        Assert.Equal("work", takenBack.GetProperty("kind").GetString());
        Assert.Equal(-9_600_000, takenBack.GetProperty("amount").GetInt64());
        Assert.Equal(paid.GetProperty("id").GetGuid(), takenBack.GetProperty("reverses").GetGuid());
        Assert.Equal("۱۰ تا را اشتباه سالم زدم", takenBack.GetProperty("reason").GetString());
        AssertPayLine(takenBack, workOrder, workOrderNumber, delivery: 2, pieces: 80);
        Assert.Equal(8_400_000, right.GetProperty("amount").GetInt64());
        Assert.Equal(JsonValueKind.Null, right.GetProperty("reverses").ValueKind);
        AssertPayLine(right, workOrder, workOrderNumber, delivery: 3, pieces: 70);

        // The rework comes back fixed and is paid then.
        await client.RecordDeliveryAsync(workOrder, 3, 10);
        Assert.Equal(9_600_000, (await AccountAsync(client, contractor)).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task A_check_typed_on_the_wrong_work_order_only_takes_its_pay_back()
    {
        using var client = await factory.CreateClientAsAsync(Role.Owner);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, contractor);
        var wrong = (await client.RecordDeliveryAsync(workOrder, 1, 40, 0, 5)).DeliveryNumbered(1);

        await client.CorrectDeliveryAsync(workOrder, wrong, 2, "مال برگه‌ی دیگری بود", 0);

        var account = await AccountAsync(client, contractor);
        Assert.Equal(0, account.GetProperty("balance").GetInt64());
        Assert.Equal([-4_800_000L, 4_800_000L], account.GetProperty("entries").EnumerateArray().Select(e => e.GetProperty("amount").GetInt64()).Order());
    }

    [Fact]
    public async Task A_check_with_no_good_piece_corrected_to_good_pieces_is_paid_with_nothing_to_take_back()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, contractor);
        var wrong = (await client.RecordDeliveryAsync(workOrder, 1, 0, 10)).DeliveryNumbered(1);

        await client.CorrectDeliveryAsync(workOrder, wrong, 2, "سالم بودند", 10);

        var account = await AccountAsync(client, contractor);
        var entry = Assert.Single(account.GetProperty("entries").EnumerateArray());
        Assert.Equal(1_200_000, entry.GetProperty("amount").GetInt64());
        Assert.Equal(3, entry.GetProperty("payLine").GetProperty("deliveryNumber").GetInt32());
    }

    [Fact]
    public async Task Pieces_moved_to_another_contractor_or_taken_back_on_a_cancellation_are_unpaid()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var first = (await client.CreateContractorAsync()).Id();
        var second = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, first);
        await client.RecordDeliveryAsync(workOrder, 1, 30);

        var moved = await client.PostAsJsonAsync(
            $"{WorkOrderApi.WorkOrders}/{workOrder}/moves",
            new { revision = 2, quantity = 20, contractorId = second, dueOn = "2099-03-20", rateKind = "model", rate = Rate },
            Cancel);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        var mistaken = await client.IssueWorkOrderAsync(50, Rate, second);
        var cancelled = await client.PostAsJsonAsync(
            $"{WorkOrderApi.WorkOrders}/{mistaken}/cancellation", new { revision = 1, reason = "تعداد را اشتباه نوشتم" }, Cancel);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        // The first keeps the pay of his thirty good pieces; nothing of the move or the
        // cancellation reaches either account.
        var firstAccount = await AccountAsync(client, first);
        Assert.Equal(3_600_000, firstAccount.GetProperty("balance").GetInt64());
        Assert.Single(firstAccount.GetProperty("entries").EnumerateArray());
        Assert.Empty((await AccountAsync(client, second)).GetProperty("entries").EnumerateArray());
    }

    [Fact]
    public async Task Of_several_deliveries_at_the_same_moment_only_one_is_paid()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, contractor);

        var deliveries = await Task.WhenAll(Enumerable.Range(1, 5).Select(_ => client.PostDeliveryAsync(workOrder, 1, 40, 0, 0)));

        Assert.Single(deliveries, delivery => delivery.StatusCode == HttpStatusCode.OK);
        var account = await AccountAsync(client, contractor);
        Assert.Equal(4_800_000, account.GetProperty("balance").GetInt64());
        Assert.Single(account.GetProperty("entries").EnumerateArray());
    }

    [Fact]
    public async Task Of_several_corrections_of_one_check_at_the_same_moment_only_one_is_saved_and_the_rest_are_told_it_changed()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, contractor);
        var wrong = (await client.RecordDeliveryAsync(workOrder, 1, 80)).DeliveryNumbered(1);

        // Five pages showing the same revision correct the same check. Each loser is stopped by the
        // work order's revision or by the ledger's unique index, whichever EF writes first; both
        // are answered as «changed meanwhile», never as a server error (ADR 0038).
        var corrections = await Task.WhenAll(Enumerable.Range(1, 5).Select(_ =>
            client.PostCorrectionAsync(workOrder, wrong, 2, "۱۰ تا را اشتباه سالم زدم", 70, 10, 0)));

        Assert.Single(corrections, correction => correction.StatusCode == HttpStatusCode.OK);
        foreach (var refused in corrections.Where(correction => correction.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("production.work_order_changed", await refused.ErrorCode());
        }

        var account = await AccountAsync(client, contractor);
        Assert.Equal(8_400_000, account.GetProperty("balance").GetInt64());
        Assert.Equal(3, account.GetProperty("entries").GetArrayLength());
        Assert.Single(account.GetProperty("entries").EnumerateArray(), e => e.GetProperty("reverses").ValueKind != JsonValueKind.Null);
    }

    [Fact]
    public async Task A_pay_line_is_audited_with_the_delivery_it_pays()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(10, Rate, contractor);
        var check = (await client.RecordDeliveryAsync(workOrder, 1, 10)).DeliveryNumbered(1);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await db.LedgerEntries.AsNoTracking().SingleAsync(e => e.WorkOrderDeliveryId == check, Cancel);
        var audit = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "ledger_entries" && e.EntityId == entry.Id.ToString(), Cancel);
        Assert.Equal(AuditAction.Created, audit.Action);
        using var changes = JsonDocument.Parse(audit.Changes);
        Assert.Equal(check, changes.RootElement.GetProperty("workOrderDeliveryId").GetProperty("new").GetGuid());
        Assert.Equal(1_200_000, changes.RootElement.GetProperty("amount").GetProperty("new").GetInt64());
        Assert.Equal("Work", changes.RootElement.GetProperty("kind").GetProperty("new").GetString());
    }

    [Fact]
    public async Task The_database_refuses_a_pay_line_that_is_not_its_deliverys_good_pieces_times_the_rate()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var other = (await client.CreateContractorAsync()).Id();
        var workOrder = await client.IssueWorkOrderAsync(100, Rate, contractor);
        var check = (await client.RecordDeliveryAsync(workOrder, 1, 10)).DeliveryNumbered(1);
        var corrected = await client.CorrectDeliveryAsync(workOrder, check, 2, "دلیل", 8);
        var reversalRow = corrected.DeliveryNumbered(2);
        var mistaken = await client.IssueWorkOrderAsync(50, Rate, contractor);
        var cancelled = await client.PostAsJsonAsync(
            $"{WorkOrderApi.WorkOrders}/{mistaken}/cancellation", new { revision = 1, reason = "دلیل" }, Cancel);
        var takeBack = (await cancelled.Body()).DeliveryNumbered(1);
        var another = await client.IssueWorkOrderAsync(10, Rate, contractor);
        var anotherCheck = (await client.RecordDeliveryAsync(another, 1, 10)).DeliveryNumbered(1);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.WorkOrders.AsNoTracking().SelectMany(w => w.Deliveries).Where(d => d.WorkOrderId == workOrder)
            .ToDictionaryAsync(d => d.Id, d => d.RecordedAt, Cancel);
        var checkEntry = await db.LedgerEntries.AsNoTracking().Where(e => e.WorkOrderDeliveryId == check).Select(e => e.Id).SingleAsync(Cancel);
        var anotherEntry = await db.LedgerEntries.AsNoTracking().Where(e => e.WorkOrderDeliveryId == anotherCheck).Select(e => e.Id).SingleAsync(Cancel);

        Task Insert(Guid ofContractor, long amount, Guid row, DateTimeOffset at, Guid? takesBack = null, string reason = "دلیل") => ExecuteAsync(
            "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, reverses_id, reason, work_order_delivery_id) "
            + "values (gen_random_uuid(), @contractor, 'Work', @amount, 'IRR', @at, @takesBack, @reason, @row)",
            ("contractor", ofContractor),
            ("amount", amount),
            ("at", at),
            ("takesBack", (object?)takesBack ?? DBNull.Value),
            ("reason", takesBack is null ? DBNull.Value : reason),
            ("row", row));

        var checkAt = rows[check];
        var reversalAt = rows[reversalRow];
        foreach (var refused in new Func<Task>[]
        {
            () => Insert(contractor, 1_199_999, check, checkAt),                   // not good pieces × rate
            () => Insert(other, 1_200_000, check, checkAt),                        // another contractor
            () => Insert(contractor, 1_200_000, check, checkAt.AddMinutes(1)),     // not at its moment
            () => Insert(contractor, 1_200_000, Guid.CreateVersion7(), checkAt),   // no such row
            () => Insert(contractor, 6_000_000, takeBack, checkAt),                // pieces taken back are unpaid
            () => Insert(contractor, -1_200_000, check, checkAt, checkEntry),      // a reversal on the check's own row
            () => Insert(contractor, -1_200_000, reversalRow, reversalAt, anotherEntry), // takes back another check's pay
            () => Insert(contractor, -1_200_000, reversalRow, reversalAt, checkEntry, "دلیل دیگر"), // not the correction's reason
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(refused);
            Assert.StartsWith("ledger_entries: a", exception.MessageText, StringComparison.Ordinal);
        }

        // The right amount for a row already paid: one entry per row, kept by the unique index.
        var twice = await Assert.ThrowsAsync<PostgresException>(() => Insert(contractor, 1_200_000, check, checkAt));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, twice.SqlState);
        Assert.Equal("ix_ledger_entries_work_order_delivery_id", twice.ConstraintName);

        // Only work names a delivery: a payment never pays a check (the trigger meets it before
        // the check constraint, which a work entry with no row meets; see LedgerTests).
        var payment = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, work_order_delivery_id) "
            + "values (gen_random_uuid(), @contractor, 'Payment', -100, 'IRR', now(), @row)",
            ("contractor", contractor),
            ("row", check)));
        Assert.StartsWith("ledger_entries: a pay line", payment.MessageText, StringComparison.Ordinal);

        // Nothing refused was saved: the right check's 8 pieces and the other work order's 10.
        Assert.Equal(2_160_000, (await AccountAsync(client, contractor)).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task The_migration_gives_the_checks_saved_before_it_their_pay_lines_and_refuses_to_roll_back_over_them()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();

        // The database as it was before 2.5: a work order at another rate than the card's, with a
        // check, a check corrected (its reversal and the right counts), a check of no good piece,
        // and pieces moved to a second contractor's work order. None of them has an entry yet.
        await migrator.MigrateAsync("20261129204715_LedgerEntries", Cancel);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        var (ali, reza, first, second) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        var (check, wrong, reversal, right, nothingGood, move) =
            (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        var at = new DateTimeOffset(2026, 11, 29, 9, 30, 0, TimeSpan.Zero);
        await using (var insert = new NpgsqlCommand(
            """
            INSERT INTO products (id, number, category_id, is_active, created_at) VALUES (@model, 101, NULL, TRUE, now());
            INSERT INTO product_parts (id, product_id, name, place, position, is_active, stage_id)
            SELECT @part, @model, 'تنه', 'Outside', 1, TRUE, id FROM stages ORDER BY position LIMIT 1;
            INSERT INTO production_orders (id, number, product_id, opened_at, revision, status) VALUES (@order, 1, @model, now(), 1, 'Open');
            INSERT INTO contractors (id, full_name, mobile_number, is_active, created_at)
            VALUES (@ali, 'علی', '09120000011', TRUE, now()), (@reza, 'رضا', '09120000012', TRUE, now());
            INSERT INTO work_orders (id, number, production_order_id, part_id, contractor_id, quantity, rate, rate_currency,
                                     model_rate, model_rate_currency, issued_at, due_on, revision)
            VALUES (@first, 1, @order, @part, @ali, 100, 150000, 'IRR', 120000, 'IRR', @at, DATE '2099-03-20', 7),
                   (@second, 2, @order, @part, @reza, 10, 120000, 'IRR', 120000, 'IRR', @at, DATE '2099-03-20', 1);
            INSERT INTO work_order_deliveries (id, work_order_id, number, accepted, rework, rejected, taken_back, recorded_at, reverses_id, reason, moved_to_work_order_id)
            VALUES (@check, @first, 1, 60, 5, 5, 0, @at, NULL, NULL, NULL),
                   (@wrong, @first, 2, 10, 0, 0, 0, @at + interval '1 minute', NULL, NULL, NULL),
                   (@reversal, @first, 3, 10, 0, 0, 0, @at + interval '2 minutes', @wrong, 'دو تا دوباره‌کاری بودند', NULL),
                   (@right, @first, 4, 8, 2, 0, 0, @at + interval '2 minutes', NULL, NULL, NULL),
                   (@nothingGood, @first, 5, 0, 3, 0, 0, @at + interval '3 minutes', NULL, NULL, NULL),
                   (@move, @first, 6, 0, 0, 0, 10, @at + interval '4 minutes', NULL, NULL, @second);
            """,
            connection))
        {
            foreach (var (name, value) in new (string, object)[]
            {
                ("model", Guid.CreateVersion7()), ("part", Guid.CreateVersion7()), ("order", Guid.CreateVersion7()),
                ("ali", ali), ("reza", reza), ("first", first), ("second", second), ("at", at),
                ("check", check), ("wrong", wrong), ("reversal", reversal), ("right", right), ("nothingGood", nothingGood), ("move", move),
            })
            {
                insert.Parameters.AddWithValue(name, value);
            }

            await insert.ExecuteNonQueryAsync(Cancel);
        }

        await migrator.MigrateAsync(cancellationToken: Cancel);

        // One entry per check of good pieces, and the reversal of the corrected one, each at its
        // row's moment and at the work order's own rate; nothing for the check of no good piece,
        // nor for the pieces moved, nor for the second contractor.
        var entries = await db.LedgerEntries.AsNoTracking().ToListAsync(Cancel);
        Assert.Equal(4, entries.Count);
        Assert.All(entries, entry => Assert.Equal(ali, entry.ContractorId));
        Assert.All(entries, entry => Assert.Equal(LedgerEntryKind.Work, entry.Kind));
        var byRow = entries.ToDictionary(entry => entry.WorkOrderDeliveryId!.Value);
        Assert.Equal(new[] { check, wrong, reversal, right }.Order(), byRow.Keys.Order());
        Assert.Equal(9_000_000, byRow[check].Amount.Amount);
        Assert.Equal(at, byRow[check].RecordedAt);
        Assert.Equal(1_500_000, byRow[wrong].Amount.Amount);
        Assert.Equal(-1_500_000, byRow[reversal].Amount.Amount);
        Assert.Equal(byRow[wrong].Id, byRow[reversal].ReversesId);
        Assert.Equal("دو تا دوباره‌کاری بودند", byRow[reversal].Reason);
        Assert.Equal(at.AddMinutes(2), byRow[reversal].RecordedAt);
        Assert.Equal(1_200_000, byRow[right].Amount.Amount);
        Assert.Equal(10_200_000, LedgerEntry.Balance(entries).Amount);

        // The entries are money: rolling the migration back refuses while they are there.
        var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync("20261129204715_LedgerEntries", Cancel));
        Assert.StartsWith("PayLines cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
        Assert.Equal(4, await db.LedgerEntries.CountAsync(Cancel));
    }

    private static void AssertPayLine(JsonElement entry, Guid workOrder, int workOrderNumber, int delivery, int pieces)
    {
        var line = entry.GetProperty("payLine");
        Assert.Equal(workOrder, line.GetProperty("workOrderId").GetGuid());
        Assert.Equal(workOrderNumber, line.GetProperty("workOrderNumber").GetInt32());
        Assert.Equal(delivery, line.GetProperty("deliveryNumber").GetInt32());
        Assert.Equal(pieces, line.GetProperty("pieces").GetInt32());
        Assert.Equal(Rate, line.GetProperty("rate").GetInt64());
    }

    private static async Task<int> NumberAsync(HttpClient client, Guid workOrder) =>
        (await (await client.GetAsync($"{WorkOrderApi.WorkOrders}/{workOrder}", Cancel)).Body()).GetProperty("number").GetInt32();

    private static async Task<JsonElement> AccountAsync(HttpClient client, Guid contractor)
    {
        var response = await client.GetAsync($"{Accounts}/{contractor}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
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
}
