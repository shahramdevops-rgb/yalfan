using System.Globalization;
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
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Ledger;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>
/// Advances, payments and deductions typed in a contractor's account (task 2.6, ADR 0039): an
/// advance or a payment records the transfer to his IBAN, a deduction says what it is for, an entry
/// typed in the account is taken back by the owner or the manager, and every one carries the
/// account's revision. The roadmap's check for 2.6: balance = earned − advances − payments (and
/// deductions) in every test case (<see cref="LedgerApi.AssertBalanceAddsUp"/>). Each test makes
/// its own contractor, because the tests of a class share one database.
/// </summary>
public sealed class PaymentTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string MaskedIban = Iban.Create(ContractorApi.Iban).Value.Masked;

    private static readonly string OtherMaskedIban = Iban.Create(ContractorApi.OtherIban).Value.Masked;

    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task The_balance_is_the_work_less_the_advances_the_payments_and_the_deductions_at_every_step()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();

        // An advance before any work is his debt (1405/09/06).
        Assert.Equal(-2_000_000, (await client.RecordTransferAsync(contractor, "advance", 2_000_000, Today)).AssertBalanceAddsUp());

        // 92 good of 100 at 120,000 Rial, the sample of 2.5.
        var workOrder = await client.IssueWorkOrderAsync(100, 120_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 92, rejected: 8);
        Assert.Equal(9_040_000, (await client.GetAccountAsync(contractor)).AssertBalanceAddsUp());

        Assert.Equal(8_940_000, (await client.RecordDeductionAsync(contractor, 100_000, "۸ تکه‌ی خراب برگه‌ی ۱")).AssertBalanceAddsUp());
        var paid = await client.RecordTransferAsync(contractor, "payment", 8_000_000, Today);
        Assert.Equal(940_000, paid.AssertBalanceAddsUp());

        // A payment typed twice: taken back, and the balance is as before it.
        var twice = await client.RecordTransferAsync(contractor, "payment", 8_000_000, Today);
        Assert.Equal(-7_060_000, twice.AssertBalanceAddsUp());
        var account = await client.ReverseEntryAsync(contractor, twice.LastEntry(), "دو بار ثبت شد");
        Assert.Equal(940_000, account.AssertBalanceAddsUp());

        // A payment beyond what he is owed is not refused: the rest is his debt, from his next work.
        Assert.Equal(-60_000, (await client.RecordTransferAsync(contractor, "payment", 1_000_000, Today)).AssertBalanceAddsUp());

        var kinds = (await client.GetAccountAsync(contractor)).Entries().Select(e => e.GetProperty("kind").GetString());
        Assert.Equal(["advance", "work", "deduction", "payment", "payment", "payment", "payment"], kinds);
    }

    [Fact]
    public async Task A_transfer_keeps_the_iban_it_went_to_the_day_it_was_sent_and_the_banks_reference()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        Assert.Equal(MaskedIban, (await client.GetAccountAsync(contractor)).GetProperty("contractor").GetProperty("maskedIban").GetString());

        var response = await client.PostTransferAsync(contractor, 0, "payment", 3_500_000, Today.AddDays(-2), " ۷۷۳۱۰۰۴۵ ");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync(Cancel);

        var account = await response.Body();
        Assert.Equal(1, account.GetProperty("revision").GetInt32());
        var transfer = Assert.Single(account.Entries()).GetProperty("transfer");
        Assert.Equal(Today.AddDays(-2), DateOnly.Parse(transfer.GetProperty("paidOn").GetString()!, CultureInfo.InvariantCulture));
        Assert.Equal(MaskedIban, transfer.GetProperty("maskedIban").GetString());
        Assert.Equal("77310045", transfer.GetProperty("bankReference").GetString());

        // Only ever masked: the whole number never leaves in an account (ADR 0019).
        Assert.DoesNotContain(ContractorApi.Iban[4..], raw, StringComparison.Ordinal);

        // His IBAN changes afterwards: the transfer still says where the money went.
        using var put = await client.PutAsJsonAsync($"{ContractorApi.Contractors}/{contractor}/iban", new { iban = ContractorApi.OtherIban }, Cancel);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var after = await client.GetAccountAsync(contractor);
        Assert.Equal(OtherMaskedIban, after.GetProperty("contractor").GetProperty("maskedIban").GetString());
        Assert.Equal(MaskedIban, Assert.Single(after.Entries()).GetProperty("transfer").GetProperty("maskedIban").GetString());

        // A deduction and a work entry record no transfer; a reference is optional.
        await client.RecordDeductionAsync(contractor, 10_000);
        await client.RecordTransferAsync(contractor, "advance", 500_000, Today);
        var entries = (await client.GetAccountAsync(contractor)).Entries();
        Assert.Equal(JsonValueKind.Null, entries[1].GetProperty("transfer").ValueKind);
        Assert.Equal(JsonValueKind.Null, entries[2].GetProperty("transfer").GetProperty("bankReference").ValueKind);
        Assert.Equal(OtherMaskedIban, entries[2].GetProperty("transfer").GetProperty("maskedIban").GetString());
    }

    [Fact]
    public async Task A_contractor_with_no_iban_gets_no_advance_or_payment_but_may_have_a_deduction()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();

        foreach (var kind in new[] { "advance", "payment" })
        {
            var refused = await client.PostTransferAsync(contractor, 0, kind, 1_000_000, Today);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
            Assert.Equal("ledger.iban_not_set", await refused.ErrorCode());
        }

        // A deduction moves no money and needs no IBAN.
        var account = await client.RecordDeductionAsync(contractor, 40_000);
        Assert.Equal(-40_000, account.AssertBalanceAddsUp());
        Assert.Equal(1, account.GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task A_page_that_did_not_see_the_last_typed_entry_is_refused_and_a_check_does_not_make_it_stale()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var payment = (await client.RecordTransferAsync(contractor, "payment", 300_000, Today)).LastEntry();

        // Each step from a page that still shows revision 0 is refused, and says the account changed.
        foreach (var stale in new[]
        {
            await client.PostTransferAsync(contractor, 0, "payment", 300_000, Today),
            await client.PostDeductionAsync(contractor, 0, 10_000, "دلیل"),
            await client.PostReversalAsync(contractor, payment, 0, "دلیل"),
            await client.PostTransferAsync(contractor, 2, "payment", 300_000, Today),
        })
        {
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            Assert.Equal("ledger.account_changed", await stale.ErrorCode());
        }

        // A check arriving meanwhile posts work but does not move the revision: a payment typed on
        // the open page is not made wrong by it.
        var workOrder = await client.IssueWorkOrderAsync(10, 50_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 10);
        Assert.Equal(1, await client.RevisionAsync(contractor));
        var saved = await client.PostTransferAsync(contractor, 1, "payment", 200_000, Today);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var account = await saved.Body();
        Assert.Equal(2, account.GetProperty("revision").GetInt32());
        Assert.Equal(0, account.AssertBalanceAddsUp());
        Assert.Equal(3, account.GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task Of_payments_sent_at_once_from_pages_of_one_revision_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostTransferAsync(contractor, 0, "payment", 700_000, Today)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("ledger.account_changed", await refused.ErrorCode());
        }

        var account = await client.GetAccountAsync(contractor);
        Assert.Equal(-700_000, account.AssertBalanceAddsUp());
        Assert.Equal(1, account.GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task The_database_keeps_two_saves_at_the_same_moment_from_taking_one_number()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var cipher = new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey });

        // Two saves of payment 1, each in its own transaction: the second waits on the first's row
        // in the unique index, then is refused by it once the first commits. Its trigger ran before
        // the first committed, so only the index can stop it.
        await using var first = new NpgsqlConnection(factory.ConnectionString);
        await using var second = new NpgsqlConnection(factory.ConnectionString);
        await first.OpenAsync(Cancel);
        await second.OpenAsync(Cancel);
        await using var firstTransaction = await first.BeginTransactionAsync(Cancel);
        await using var secondTransaction = await second.BeginTransactionAsync(Cancel);
        await PayOneAsync(first, contractor, cipher);

        var waiting = PayOneAsync(second, contractor, cipher);
        await WaitUntilBlockedAsync(second.ProcessID);
        await firstTransaction.CommitAsync(Cancel);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => waiting);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, refused.SqlState);
        Assert.Equal("ix_ledger_entries_contractor_id_typed_number", refused.ConstraintName);
        await secondTransaction.RollbackAsync(Cancel);

        var account = await client.GetAccountAsync(contractor);
        Assert.Equal(-100_000, account.AssertBalanceAddsUp());
        Assert.Equal(1, account.GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task The_day_of_a_transfer_is_today_or_within_the_last_month()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();

        var future = await client.PostTransferAsync(contractor, 0, "payment", 100_000, Today.AddDays(1));
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        Assert.Equal("ledger.paid_on_future", await future.ErrorCode());

        var old = await client.PostTransferAsync(contractor, 0, "payment", 100_000, Today.AddDays(-BankTransfer.PaidOnMaxDaysBack - 1));
        Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);
        Assert.Equal("ledger.paid_on_too_old", await old.ErrorCode());

        var account = await client.RecordTransferAsync(contractor, "payment", 100_000, Today.AddDays(-BankTransfer.PaidOnMaxDaysBack));
        Assert.Equal(-100_000, account.AssertBalanceAddsUp());
    }

    [Fact]
    public async Task Wrong_fields_are_refused_by_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var transfers = $"{LedgerApi.Accounts}/{contractor}/transfers";

        Assert.Equal("ledger.amount_not_positive", await (await client.PostTransferAsync(contractor, 0, "payment", 0, Today)).FieldCodeAsync("amount"));
        Assert.Equal("ledger.amount_not_positive", await (await client.PostTransferAsync(contractor, 0, "advance", -5, Today)).FieldCodeAsync("amount"));
        Assert.Equal("ledger.amount_not_positive", await (await client.PostDeductionAsync(contractor, 0, 0, "دلیل")).FieldCodeAsync("amount"));

        // At most 15 digits, the panel's field: near long's end the account's sum would overflow.
        Assert.Equal(
            "ledger.amount_too_large",
            await (await client.PostTransferAsync(contractor, 0, "payment", LedgerEntry.MaxTypedAmount + 1, Today)).FieldCodeAsync("amount"));
        Assert.Equal("ledger.amount_too_large", await (await client.PostDeductionAsync(contractor, 0, long.MaxValue, "دلیل")).FieldCodeAsync("amount"));
        Assert.Equal("validation.invalid", await (await client.PostTransferAsync(contractor, 0, "deduction", 100, Today)).FieldCodeAsync("kind"));
        Assert.Equal("validation.invalid", await (await client.PostTransferAsync(contractor, 0, "work", 100, Today)).FieldCodeAsync("kind"));
        Assert.Equal("validation.too_small", await (await client.PostTransferAsync(contractor, -1, "payment", 100, Today)).FieldCodeAsync("revision"));
        Assert.Equal(
            "validation.too_long",
            await (await client.PostTransferAsync(contractor, 0, "payment", 100, Today, new string('7', BankTransfer.BankReferenceMaxLength + 1))).FieldCodeAsync("bankReference"));
        Assert.Equal("validation.required", await (await client.PostDeductionAsync(contractor, 0, 100, "  ")).FieldCodeAsync("reason"));
        Assert.Equal(
            "validation.too_long",
            await (await client.PostDeductionAsync(contractor, 0, 100, new string('ا', LedgerEntry.ReasonMaxLength + 1))).FieldCodeAsync("reason"));

        var empty = await client.PostAsJsonAsync(transfers, new { }, Cancel);
        Assert.Equal("validation.required", await empty.FieldCodeAsync("revision"));
        Assert.Equal("validation.required", await (await client.PostAsJsonAsync(transfers, new { }, Cancel)).FieldCodeAsync("kind"));
        Assert.Equal("validation.required", await (await client.PostAsJsonAsync(transfers, new { }, Cancel)).FieldCodeAsync("amount"));
        Assert.Equal("validation.required", await (await client.PostAsJsonAsync(transfers, new { }, Cancel)).FieldCodeAsync("paidOn"));
        Assert.Equal("validation.required", await (await client.PostAsJsonAsync(transfers, new { }, Cancel)).FieldCodeAsync("fromAccountId"));

        // Nothing refused was saved.
        Assert.Equal(0, await client.RevisionAsync(contractor));
    }

    [Fact]
    public async Task Every_staff_role_records_and_only_the_owner_and_the_manager_take_an_entry_back()
    {
        using var operatorClient = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await operatorClient.CreateContractorAsync(iban: ContractorApi.Iban)).Id();

        foreach (var role in new[] { Role.Owner, Role.Manager, Role.Operator })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            await staff.RecordTransferAsync(contractor, "advance", 100_000, Today);
            await staff.RecordTransferAsync(contractor, "payment", 100_000, Today);
            await staff.RecordDeductionAsync(contractor, 100_000);
        }

        var payment = (await operatorClient.GetAccountAsync(contractor)).LastEntry();
        var refused = await operatorClient.PostReversalAsync(contractor, payment, 9, "دلیل");
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);

        using var anonymous = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostTransferAsync(contractor, 9, "payment", 100, Today)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostDeductionAsync(contractor, 9, 100, "دلیل")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostReversalAsync(contractor, payment, 9, "دلیل")).StatusCode);

        foreach (var role in new[] { Role.Owner, Role.Manager })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var entry = (await staff.GetAccountAsync(contractor)).Entries()
                .First(e => e.GetProperty("reversedBy").ValueKind == JsonValueKind.Null && e.GetProperty("reverses").ValueKind == JsonValueKind.Null)
                .GetProperty("id").GetGuid();
            await staff.ReverseEntryAsync(contractor, entry);
        }

        var account = await operatorClient.GetAccountAsync(contractor);
        Assert.Equal(11, account.GetProperty("revision").GetInt32());
        Assert.Equal(-700_000, account.AssertBalanceAddsUp());
    }

    [Fact]
    public async Task A_work_entry_is_taken_back_only_by_its_deliverys_correction()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var workOrder = await client.IssueWorkOrderAsync(10, 80_000, contractor);
        await client.RecordDeliveryAsync(workOrder, 1, 10);
        var work = (await client.GetAccountAsync(contractor)).LastEntry();

        var refused = await client.PostReversalAsync(contractor, work, 0, "دلیل");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("ledger.work_entry_not_reversible", await refused.ErrorCode());
        Assert.Equal(800_000, (await client.GetAccountAsync(contractor)).AssertBalanceAddsUp());
    }

    [Fact]
    public async Task The_account_counts_the_pieces_out_for_rework_and_a_payment_still_goes_through()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var first = await client.IssueWorkOrderAsync(10, 100_000, contractor);
        var second = await client.IssueWorkOrderAsync(10, 100_000, contractor);
        await client.RecordDeliveryAsync(first, 1, 5, rework: 3);
        await client.RecordDeliveryAsync(second, 1, 6, rework: 2);
        Assert.Equal(5, (await client.GetAccountAsync(contractor)).GetProperty("reworkOutstanding").GetInt32());

        // Only a warning on the page: holding the money back is the owner's call (1405/09/06).
        var paid = await client.RecordTransferAsync(contractor, "payment", 1_100_000, Today);
        Assert.Equal(5, paid.GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal(0, paid.AssertBalanceAddsUp());

        // The fixed pieces come back good: no rework is out, and they are paid once.
        await client.RecordDeliveryAsync(first, 2, 3);
        var account = await client.GetAccountAsync(contractor);
        Assert.Equal(2, account.GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal(300_000, account.AssertBalanceAddsUp());
    }

    [Fact]
    public async Task A_deduction_says_what_it_is_for_and_its_reversal_why_it_was_taken_back()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        var deduction = (await client.RecordDeductionAsync(contractor, 60_000, " ۲ تکه‌ی خراب برگه‌ی ۱۹ ")).LastEntry();

        var account = await client.ReverseEntryAsync(contractor, deduction, "مدیر بخشید");

        var entries = account.Entries();
        Assert.Equal("deduction", entries[0].GetProperty("kind").GetString());
        Assert.Equal(-60_000, entries[0].GetProperty("amount").GetInt64());
        Assert.Equal("۲ تکه‌ی خراب برگه‌ی ۱۹", entries[0].GetProperty("reason").GetString());
        Assert.Equal(60_000, entries[1].GetProperty("amount").GetInt64());
        Assert.Equal("مدیر بخشید", entries[1].GetProperty("reason").GetString());
        Assert.Equal(deduction, entries[1].GetProperty("reverses").GetGuid());
        Assert.Equal(0, account.AssertBalanceAddsUp());
        Assert.Equal(2, account.GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task The_database_refuses_a_typed_entry_out_of_turn_or_without_its_transfer_or_its_reason()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        await client.RecordDeductionAsync(contractor, 10_000);

        Task Insert(string kind, int? number, string? reason = null, long amount = -100) => ExecuteAsync(
            "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, reason, typed_number) "
            + "values (gen_random_uuid(), @contractor, @kind, @amount, 'IRR', now(), @reason, @number)",
            ("contractor", contractor),
            ("kind", kind),
            ("amount", amount),
            ("reason", (object?)reason ?? DBNull.Value),
            ("number", (object?)number ?? DBNull.Value));

        // The account's next number is 2: not 3, not 1 again.
        foreach (var number in new[] { 3, 1, 0 })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => Insert("Deduction", number, "دلیل"));
            Assert.StartsWith("ledger_entries: a typed entry takes the next number", exception.MessageText, StringComparison.Ordinal);
        }

        foreach (var (kind, number, reason, constraint) in new (string, int?, string?, string)[]
        {
            ("Deduction", null, "دلیل", "ck_ledger_entries_typed_number"),   // typed, so numbered
            ("Deduction", 2, null, "ck_ledger_entries_reason"),             // a deduction says what for
            ("Payment", 2, null, "ck_ledger_entries_transfer"),             // a payment records its transfer
            ("Advance", 2, null, "ck_ledger_entries_transfer"),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => Insert(kind, number, reason));
            Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
            Assert.Equal(constraint, exception.ConstraintName);
        }

        // A typed amount of more than 15 digits, which the API refuses first.
        var tooMuch = await Assert.ThrowsAsync<PostgresException>(() => Insert("Deduction", 2, "دلیل", -(LedgerEntry.MaxTypedAmount + 1)));
        Assert.Equal("ck_ledger_entries_typed_amount", tooMuch.ConstraintName);

        // A transfer is one payment's: a second entry naming it is refused by the unique index.
        var transfer = await SingleTransferIdAsync(await client.RecordTransferAsync(contractor, "payment", 100_000, Today));
        var shared = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, typed_number, bank_transfer_id) "
            + "values (gen_random_uuid(), @contractor, 'Payment', -100, 'IRR', now(), 3, @transfer)",
            ("contractor", contractor),
            ("transfer", transfer)));
        Assert.Equal("ix_ledger_entries_bank_transfer_id", shared.ConstraintName);

        Assert.Equal(-110_000, (await client.GetAccountAsync(contractor)).AssertBalanceAddsUp());
    }

    [Theory]
    [InlineData("update bank_transfers set bank_reference = '1'")]
    [InlineData("update bank_transfers set paid_on = paid_on - 1")]
    [InlineData("delete from bank_transfers")]
    [InlineData("truncate bank_transfers cascade")]
    public async Task The_database_refuses_to_change_or_delete_a_transfer(string sql)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        await client.RecordTransferAsync(contractor, "payment", 300_000, Today, "4455");

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));

        Assert.StartsWith("bank_transfers", exception.MessageText, StringComparison.Ordinal);
        var transfer = Assert.Single((await client.GetAccountAsync(contractor)).Entries()).GetProperty("transfer");
        Assert.Equal("4455", transfer.GetProperty("bankReference").GetString());
    }

    [Fact]
    public async Task A_transfer_is_audited_without_its_iban()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var account = await client.RecordTransferAsync(contractor, "advance", 300_000, Today, "4455");
        var transfer = await SingleTransferIdAsync(account);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "bank_transfers" && e.EntityId == transfer.ToString(), Cancel);
        Assert.NotNull(entry.UserId);
        using var changes = JsonDocument.Parse(entry.Changes);
        Assert.True(changes.RootElement.GetProperty("iban").GetProperty("redacted").GetBoolean());
        Assert.Equal(JsonValueKind.Null, changes.RootElement.GetProperty("iban").GetProperty("new").ValueKind);
        Assert.Equal("4455", changes.RootElement.GetProperty("bankReference").GetProperty("new").GetString());
        Assert.DoesNotContain(ContractorApi.Iban[4..], entry.Changes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_migration_refuses_entries_typed_before_it_and_rolling_back_over_transfers()
    {
        // Before 2.6 no route typed an entry; one written by hand stops the migration with its reason.
        var (before, beforeConnection) = await NewDatabaseAsync();
        await using (var db = before)
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261129214033_PayLines", Cancel);
            await ExecuteOnAsync(
                beforeConnection,
                """
                INSERT INTO contractors (id, full_name, mobile_number, is_active, created_at) VALUES ('0193a9c0-0000-7000-8000-000000000001', 'علی', '09120000021', TRUE, now());
                INSERT INTO ledger_entries (id, contractor_id, kind, amount, currency, recorded_at)
                VALUES (gen_random_uuid(), '0193a9c0-0000-7000-8000-000000000001', 'Payment', -100, 'IRR', now());
                """);

            var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(cancellationToken: Cancel));
            Assert.StartsWith("BankTransfers: ledger_entries holds entries typed before task 2.6", refused.MessageText, StringComparison.Ordinal);
        }

        // A transfer is money: rolling the migration back refuses while there is one. Written by hand as it was then,
        // since the transfers of today have more columns (PaymentsFromAccounts, which refuses for itself).
        var (after, afterConnection) = await NewDatabaseAsync();
        await using (var db = after)
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261130161932_BankTransfers", Cancel);
            await ExecuteOnAsync(
                afterConnection,
                """
                INSERT INTO contractors (id, full_name, mobile_number, is_active, created_at) VALUES ('0193a9c0-0000-7000-8000-000000000002', 'رضا', '09120000022', TRUE, now());
                INSERT INTO bank_transfers (id, iban, paid_on) VALUES ('0193a9c0-0000-7000-8000-000000000003', 'encrypted', current_date);
                INSERT INTO ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, typed_number, bank_transfer_id)
                VALUES (gen_random_uuid(), '0193a9c0-0000-7000-8000-000000000002', 'Payment', -100, 'IRR', now(), 1, '0193a9c0-0000-7000-8000-000000000003');
                """);

            var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync("20261129214033_PayLines", Cancel));
            Assert.StartsWith("BankTransfers cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Writes payment 1 of <paramref name="contractor"/>, of 100,000 Rial, on an open transaction of <paramref name="connection"/>. Of a
    /// day before the tests' bank account was added, so it has no row there and nothing but the contractor's number to wait for.
    /// </summary>
    private static async Task PayOneAsync(NpgsqlConnection connection, Guid contractor, IbanCipher cipher)
    {
        var transfer = Guid.CreateVersion7();
        await using var command = new NpgsqlCommand(
            "insert into bank_transfers (id, iban, money_account_id, paid_on) values (@transfer, @iban, @account, '2025-12-31'); "
            + "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, typed_number, bank_transfer_id) "
            + "values (gen_random_uuid(), @contractor, 'Payment', -100000, 'IRR', now(), 1, @transfer)",
            connection);
        command.Parameters.AddWithValue("transfer", transfer);
        command.Parameters.AddWithValue("account", ApiFactory.BankAccountId);
        command.Parameters.AddWithValue("iban", cipher.Encrypt(ContractorApi.Iban));
        command.Parameters.AddWithValue("contractor", contractor);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    /// <summary>Waits until the backend <paramref name="pid"/> waits on a lock, so the order of the two saves is the test's, not chance.</summary>
    private async Task WaitUntilBlockedAsync(int pid)
    {
        await using var watcher = new NpgsqlConnection(factory.ConnectionString);
        await watcher.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand("select wait_event_type from pg_stat_activity where pid = @pid", watcher);
        command.Parameters.AddWithValue("pid", pid);

        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (await command.ExecuteScalarAsync(Cancel) is "Lock")
            {
                return;
            }

            await Task.Delay(25, Cancel);
        }

        Assert.Fail("The second save never waited on the first.");
    }

    private async Task<Guid> SingleTransferIdAsync(JsonElement account)
    {
        var entry = account.LastEntry();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.LedgerEntries.AsNoTracking().Where(e => e.Id == entry).Select(e => e.BankTransferId!.Value).SingleAsync(Cancel);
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
