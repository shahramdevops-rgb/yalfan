using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Ledger;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Ledger.MoneyAccountApi;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>
/// A contractor's advance or payment leaves one of the workshop's bank accounts (task 7.1c, ADR 0093). The roadmap's check:
/// it lowers that account by itself, and taking it back raises it again. Each test makes its own accounts and contractors,
/// because the tests of a class share one database.
/// </summary>
public sealed class PaymentAccountTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string PaymentAccounts = "/panel/ledger/payment-accounts";

    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Theory]
    [InlineData("payment")]
    [InlineData("advance")]
    public async Task Money_sent_to_a_contractor_lowers_its_account_and_taking_it_back_raises_it_again(string kind)
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, name) = await ContractorAsync(client);
        var bank = await client.CreateMoneyAccountAsync(50_000_000);

        var paid = await client.RecordTransferAsync(contractor, kind, 12_000_000, Today, "7731", bank.Id());

        Assert.Equal(-12_000_000, paid.AssertBalanceAddsUp());
        var from = Assert.Single(paid.Entries()).GetProperty("transfer").GetProperty("fromAccount");
        Assert.Equal((bank.Id(), bank.GetProperty("name").GetString()), (from.Id(), from.GetProperty("name").GetString()));

        Assert.Equal((38_000_000, 2), Read(await client.GetMoneyAccountAsync(bank.Id())));
        var row = (await client.GetRowsAsync(bank.Id()))[0];
        Assert.Equal(("payment", -12_000_000, Today), (row.GetProperty("kind").GetString(), row.GetProperty("amount").GetInt64(), Day(row)));
        Assert.Equal(JsonValueKind.Null, row.GetProperty("reason").ValueKind);
        AssertPaidTo(row);

        var back = await client.ReverseEntryAsync(contractor, paid.LastEntry(), "دو بار ثبت شد");

        Assert.Equal(0, back.AssertBalanceAddsUp());
        Assert.Equal((50_000_000, 3), Read(await client.GetMoneyAccountAsync(bank.Id())));
        var rows = await client.GetRowsAsync(bank.Id());
        Assert.Equal((12_000_000, "دو بار ثبت شد", row.Id()), (rows[0].GetProperty("amount").GetInt64(), rows[0].GetProperty("reason").GetString(), rows[0].GetProperty("reverses").GetGuid()));
        Assert.Equal(rows[0].Id(), rows[1].GetProperty("reversedBy").GetGuid());
        AssertPaidTo(rows[0]);

        // The row that takes one back says whom it went to with the payment itself on another page.
        var last = await (await client.GetAsync($"{MoneyAccounts}/{bank.Id()}/movements?pageSize=1", Cancel)).OkAsync();
        AssertPaidTo(Assert.Single(last.GetProperty("items").EnumerateArray()));

        void AssertPaidTo(JsonElement written)
        {
            var payment = written.GetProperty("payment");
            Assert.Equal((contractor, name), (payment.GetProperty("contractorId").GetGuid(), payment.GetProperty("fullName").GetString()));
            Assert.Equal((kind, "7731"), (payment.GetProperty("kind").GetString(), payment.GetProperty("bankReference").GetString()));
        }
    }

    [Fact]
    public async Task A_deduction_and_a_payment_refused_leave_the_account_as_it_was()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, _) = await ContractorAsync(client);
        var bank = (await client.CreateMoneyAccountAsync(1_000)).Id();

        await client.ReverseEntryAsync(contractor, (await client.RecordDeductionAsync(contractor, 500)).LastEntry());
        await RefusedAsync(
            await client.PostTransferAsync(contractor, 0, "payment", 100, Today, from: bank), HttpStatusCode.Conflict, "ledger.account_changed");

        Assert.Equal((1_000, 1), Read(await client.GetMoneyAccountAsync(bank)));
    }

    [Fact]
    public async Task Money_sent_before_the_account_was_added_is_in_its_opening_already()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, _) = await ContractorAsync(client);
        var bank = await client.CreateMoneyAccountAsync(1_000);

        // He was paid, so his account has it, and it says from where; the bank's number had it out of it already.
        var paid = await client.RecordTransferAsync(contractor, "payment", 100, Today.AddDays(-1), from: bank.Id());
        Assert.Equal(-100, paid.AssertBalanceAddsUp());
        Assert.Equal(bank.Id(), Assert.Single(paid.Entries()).GetProperty("transfer").GetProperty("fromAccount").Id());
        Assert.Equal((1_000, 1), Read(await client.GetMoneyAccountAsync(bank.Id())));

        // Taken back, it did not leave that number either.
        Assert.Equal(0, (await client.ReverseEntryAsync(contractor, paid.LastEntry())).AssertBalanceAddsUp());
        Assert.Equal((1_000, 1), Read(await client.GetMoneyAccountAsync(bank.Id())));

        // Of the first day itself it is taken to have left after the balance was read.
        await client.RecordTransferAsync(contractor, "payment", 100, Today, from: bank.Id());
        Assert.Equal((900, 2), Read(await client.GetMoneyAccountAsync(bank.Id())));
    }

    [Fact]
    public async Task A_payment_leaves_a_bank_account_that_is_there()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, _) = await ContractorAsync(client);
        var till = (await client.CreateMoneyAccountAsync(1_000, "cash")).Id();

        // Nobody is paid in cash (1405/09/06).
        foreach (var from in new[] { till, Guid.CreateVersion7() })
        {
            await RefusedAsync(
                await client.PostTransferAsync(contractor, 0, "payment", 100, Today, from: from), HttpStatusCode.NotFound, "ledger.payment_account_not_found");
        }

        Assert.Equal(0, await client.RevisionAsync(contractor));
        Assert.Equal((1_000, 1), Read(await client.GetMoneyAccountAsync(till)));

        // One switched off since the page was opened was paid from all the same.
        var closed = (await client.CreateMoneyAccountAsync(1_000)).Id();
        await (await client.PostAsync($"{MoneyAccounts}/{closed}/deactivate", null, Cancel)).OkAsync();
        await client.RecordTransferAsync(contractor, "payment", 100, Today, from: closed);
        Assert.Equal((900, 2), Read(await client.GetMoneyAccountAsync(closed)));
    }

    [Fact]
    public async Task The_operator_picks_an_account_by_its_name_and_sees_nothing_of_what_is_in_it()
    {
        using var manager = await factory.CreateClientAsAsync(Role.Manager);
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (contractor, _) = await ContractorAsync(manager);
        var bank = await manager.CreateMoneyAccountAsync(987_654_321);
        var other = await manager.CreateMoneyAccountAsync(987_654_321);
        var till = await manager.CreateMoneyAccountAsync(987_654_321, "cash");

        var raw = await (await office.GetAsync(PaymentAccounts, Cancel)).Content.ReadAsStringAsync(Cancel);
        Assert.DoesNotContain("987654321", raw, StringComparison.Ordinal);

        var offered = await OfferedAsync(office);
        Assert.Equal(
            (true, true, false), (offered.Ids.Contains(bank.Id()), offered.Ids.Contains(other.Id()), offered.Ids.Contains(till.Id())));
        Assert.All(offered.Accounts, account => Assert.Equal(["id", "name"], account.EnumerateObject().Select(property => property.Name)));

        // The form starts with the one the last payment left: neither one taken back nor one no longer in use.
        await office.RecordTransferAsync(contractor, "payment", 100, Today, from: bank.Id());
        Assert.Equal(bank.Id(), (await OfferedAsync(office)).Last);

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        var paid = await office.RecordTransferAsync(contractor, "payment", 100, Today, from: other.Id());
        Assert.Equal(other.Id(), (await OfferedAsync(office)).Last);
        await manager.ReverseEntryAsync(contractor, paid.LastEntry());
        Assert.Equal(bank.Id(), (await OfferedAsync(office)).Last);

        await (await manager.PostAsync($"{MoneyAccounts}/{bank.Id()}/deactivate", null, Cancel)).OkAsync();
        offered = await OfferedAsync(office);
        Assert.Null(offered.Last);
        Assert.DoesNotContain(bank.Id(), offered.Ids);

        using var nobody = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.GetAsync(PaymentAccounts, Cancel)).StatusCode);
    }

    [Fact]
    public async Task A_payment_is_not_taken_back_from_the_workshops_account_alone()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, _) = await ContractorAsync(client);
        var bank = (await client.CreateMoneyAccountAsync(1_000)).Id();
        var paid = await client.RecordTransferAsync(contractor, "payment", 100, Today, from: bank);
        var row = await client.LastRowAsync(bank);

        // The account's page that did not see it is told so first, as of any row.
        await RefusedAsync(await client.PostMoneyAsync(bank, 1, "in", 5, Today), HttpStatusCode.Conflict, "money_account.changed");
        await RefusedAsync(await client.PostRowBackAsync(bank, row, 2), HttpStatusCode.UnprocessableEntity, "money_account.payment_not_reversible");
        Assert.Equal((900, 2), Read(await client.GetMoneyAccountAsync(bank)));

        await client.ReverseEntryAsync(contractor, paid.LastEntry());
        await RefusedAsync(
            await client.PostRowBackAsync(bank, await client.LastRowAsync(bank), 3), HttpStatusCode.UnprocessableEntity, "money_account.payment_not_reversible");

        // A payment is no kind of money typed by hand.
        Assert.NotNull(await (await client.PostMoneyAsync(bank, 3, "payment", 5, Today)).FieldCodeAsync("kind"));
        Assert.Equal((1_000, 3), Read(await client.GetMoneyAccountAsync(bank)));
    }

    [Fact]
    public async Task Payments_out_of_one_account_at_once_are_all_saved_one_after_the_other()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000)).Id();
        var till = (await client.CreateMoneyAccountAsync(100_000, "cash")).Id();
        var contractors = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            contractors.Add((await ContractorAsync(client)).Id);
        }

        // Neither page shows the account, so neither is stale (ADR 0093 point 27).
        var paid = await Task.WhenAll(contractors.Select(contractor => client.PostTransferAsync(contractor, 0, "payment", 1_000, Today, from: bank)));
        var entries = new List<Guid>();
        foreach (var response in paid)
        {
            entries.Add((await response.OkAsync()).LastEntry());
        }

        Assert.Equal((94_000, 7), Read(await client.GetMoneyAccountAsync(bank)));

        // Taken back at once with money moved both ways and rows typed on the account's own page, none of which break one off.
        var others = new[]
        {
            client.PostMoveAsync(bank, 7, till, 10, Today),
            client.PostMoveAsync(till, 1, bank, 10, Today),
            client.PostMoneyAsync(bank, 7, "in", 10, Today),
        };
        var backs = await Task.WhenAll(contractors.Select((contractor, i) => client.PostReversalAsync(contractor, entries[i], 1, "دلیل")));
        Assert.All(backs, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        foreach (var other in await Task.WhenAll(others))
        {
            if (other.StatusCode != HttpStatusCode.OK)
            {
                await RefusedAsync(other, HttpStatusCode.Conflict, "money_account.changed");
            }
        }

        // Every row numbered with no gap, and what is there is their sum.
        var rows = await client.GetRowsAsync(bank);
        Assert.Equal(Enumerable.Range(1, rows.Count).Reverse(), rows.Select(row => row.GetProperty("number").GetInt32()));
        Assert.Equal(rows.Sum(row => row.GetProperty("amount").GetInt64()), (await client.GetMoneyAccountAsync(bank)).Balance());
        Assert.Equal(0, rows.Where(row => row.GetProperty("kind").GetString() == "payment").Sum(row => row.GetProperty("amount").GetInt64()));
    }

    [Fact]
    public async Task A_payment_is_not_refused_for_another_out_of_the_same_account_whenever_that_one_lands()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var moment = new CommandMoment();
        using var watched = moment.Watch(factory);
        using var late = watched.CreateClient();
        late.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;

        // Another contractor is paid before the first command of a payment, and of its taking back, then before the second,
        // up to the one that holds the account: from there the other one waits for this.
        foreach (var takesBack in new[] { false, true })
        {
            var commands = new List<string>();
            do
            {
                var bank = (await client.CreateMoneyAccountAsync(1_000)).Id();
                var (contractor, _) = await ContractorAsync(client);
                var (other, _) = await ContractorAsync(client);
                var entry = takesBack ? (await client.RecordTransferAsync(contractor, "payment", 100, Today, from: bank)).LastEntry() : default;
                moment.Before(commands.Count + 1, async () => await (await client.PostTransferAsync(other, 0, "payment", 7, Today, from: bank)).OkAsync());

                var response = takesBack
                    ? await late.PostReversalAsync(contractor, entry, 1, "دلیل")
                    : await late.PostTransferAsync(contractor, 0, "payment", 100, Today, from: bank);

                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                commands.Add(Assert.IsType<string>(moment.Command));
                Assert.Equal(takesBack ? (993, 4) : (893, 3), Read(await client.GetMoneyAccountAsync(bank)));
            }
            while (!commands[^1].Contains("FOR NO KEY UPDATE", StringComparison.Ordinal));

            Assert.InRange(commands.Count, 4, 15);
        }
    }

    [Fact]
    public async Task A_payment_taken_back_by_two_people_is_taken_back_once_whichever_moment_the_other_lands_in()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var moment = new CommandMoment();
        using var watched = moment.Watch(factory);
        using var late = watched.CreateClient();
        late.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;

        var commands = new List<string>();
        do
        {
            var bank = (await client.CreateMoneyAccountAsync(1_000)).Id();
            var (contractor, _) = await ContractorAsync(client);
            var entry = (await client.RecordTransferAsync(contractor, "payment", 100, Today, from: bank)).LastEntry();
            moment.Before(commands.Count + 1, async () => await (await client.PostReversalAsync(contractor, entry, 1, "دلیل")).OkAsync());

            await RefusedAsync(await late.PostReversalAsync(contractor, entry, 1, "دلیل"), HttpStatusCode.Conflict, "ledger.account_changed");

            commands.Add(Assert.IsType<string>(moment.Command));
            Assert.Equal((1_000, 3), Read(await client.GetMoneyAccountAsync(bank)));
        }
        while (!commands[^1].Contains("FOR NO KEY UPDATE", StringComparison.Ordinal));

        Assert.InRange(commands.Count, 4, 15);
    }

    [Fact]
    public async Task A_payment_is_taken_back_out_of_an_account_since_made_the_cash_and_switched_off()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, _) = await ContractorAsync(client);
        var bank = await client.CreateMoneyAccountAsync(1_000);
        var entry = (await client.RecordTransferAsync(contractor, "payment", 100, Today, from: bank.Id())).LastEntry();

        await (await client.PutAsJsonAsync($"{MoneyAccounts}/{bank.Id()}", new { name = bank.GetProperty("name").GetString(), kind = "cash" }, Cancel)).OkAsync();
        await (await client.PostAsync($"{MoneyAccounts}/{bank.Id()}/deactivate", null, Cancel)).OkAsync();
        Assert.Equal("payment", (await client.GetRowsAsync(bank.Id()))[0].GetProperty("kind").GetString());

        await (await client.PostReversalAsync(contractor, entry, 1, "دلیل")).OkAsync();
        Assert.Equal((1_000, 3), Read(await client.GetMoneyAccountAsync(bank.Id())));
    }

    [Fact]
    public async Task Of_one_payment_sent_twice_at_once_the_account_has_one_row()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, _) = await ContractorAsync(client);
        var bank = (await client.CreateMoneyAccountAsync(1_000)).Id();

        var sent = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostTransferAsync(contractor, 0, "payment", 100, Today, from: bank)));
        var entry = (await (await OneSavedAsync(sent)).Body()).LastEntry();
        Assert.Equal((900, 2), Read(await client.GetMoneyAccountAsync(bank)));

        await OneSavedAsync(await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostReversalAsync(contractor, entry, 1, "دلیل"))));
        Assert.Equal((1_000, 3), Read(await client.GetMoneyAccountAsync(bank)));
    }

    [Fact]
    public async Task The_database_refuses_a_payment_in_one_of_its_two_accounts_alone()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, _) = await ContractorAsync(client);
        var bank = (await client.CreateMoneyAccountAsync(1_000)).Id();
        var other = (await client.CreateMoneyAccountAsync(1_000)).Id();
        var paid = await client.RecordTransferAsync(contractor, "payment", 100, Today, from: bank);
        var row = await client.LastRowAsync(bank);

        const string Transfer = "insert into bank_transfers (id, iban, money_account_id, paid_on) values (@transfer, 'encrypted', @bank, @today); ";
        const string Entry = "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, typed_number, bank_transfer_id) "
            + "values (gen_random_uuid(), @contractor, 'Payment', -100, 'IRR', @now, 2, @transfer); ";
        const string EntryBack = "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, typed_number, reverses_id, reason) "
            + "values (gen_random_uuid(), @contractor, 'Payment', 100, 'IRR', @now, 2, @entry, 'دلیل'); ";
        static string Row(string values) =>
            "insert into money_movements (id, account_id, kind, amount, currency, occurred_on, number, recorded_at, bank_transfer_id, reverses_id, reason) "
            + $"values (gen_random_uuid(), {values}); ";
        const string LeftHere = "bank_transfers: a transfer is a row of the account it left";
        const string ItsEntry = "money_movements: a payment is an entry of a contractor's account";

        foreach (var (sql, message) in new[]
        {
            ("insert into bank_transfers (id, iban, paid_on) values (@transfer, 'encrypted', @today); " + Entry, "bank_transfers: a transfer says which"),
            (Transfer + Entry, LeftHere),
            (Transfer + Row("@bank, 'Payment', -100, 'IRR', @today, 3, @now, @transfer, null, null"), ItsEntry),
            (Transfer + Entry + Row("@bank, 'Payment', -99, 'IRR', @today, 3, @now, @transfer, null, null"), ItsEntry),
            (Transfer + Entry + Row("@bank, 'Payment', -100, 'IRR', @today + 1, 3, @now, @transfer, null, null"), ItsEntry),
            (Transfer + Entry + Row("@other, 'Payment', -100, 'IRR', @today, 2, @now, @transfer, null, null"), ItsEntry),
            (EntryBack, "ledger_entries: a payment is taken back in the workshop's account too"),
            (Row("@bank, 'Payment', 100, 'IRR', @today, 3, @now, null, @row, 'دلیل'"), "money_movements: a payment is taken back in the contractor's account too"),
        })
        {
            var refused = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));
            Assert.StartsWith(message, refused.MessageText, StringComparison.Ordinal);
        }

        // Only a payment names a transfer, and always.
        foreach (var values in new[] { "@bank, 'Payment', -100, 'IRR', @today, 3, @now, null, null, null", "@bank, 'Out', -100, 'IRR', @today, 3, @now, @transfer, null, 'دلیل'" })
        {
            var refused = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(Transfer + Row(values)));
            Assert.Equal("ck_money_movements_payment", refused.ConstraintName);
        }

        // Written, and then taken back, in both, it passes.
        await ExecuteAsync(EntryBack + Row("@bank, 'Payment', 100, 'IRR', @today, 3, @now, null, @row, 'دلیل'"));
        Assert.Equal((1_000, 3), Read(await client.GetMoneyAccountAsync(bank)));
        Assert.Equal(0, (await client.GetAccountAsync(contractor)).AssertBalanceAddsUp());

        async Task ExecuteAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(factory.ConnectionString);
            await connection.OpenAsync(Cancel);
            await using var transaction = await connection.BeginTransactionAsync(Cancel);
            await using (var command = new NpgsqlCommand(sql, connection, transaction))
            {
                foreach (var (name, value) in new (string, object)[]
                {
                    ("transfer", Guid.CreateVersion7()), ("bank", bank), ("other", other), ("contractor", contractor), ("entry", paid.LastEntry()),
                    ("row", row), ("today", Today), ("now", factory.Time.GetUtcNow()),
                })
                {
                    if (sql.Contains($"@{name}", StringComparison.Ordinal))
                    {
                        command.Parameters.AddWithValue(name, value);
                    }
                }

                await command.ExecuteNonQueryAsync(Cancel);
            }

            await transaction.CommitAsync(Cancel);
        }
    }

    [Fact]
    public async Task A_payment_recorded_before_keeps_no_account_and_the_migration_is_not_rolled_back_over_one_that_has()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).UseSnakeCaseNamingConvention().Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261227011647_MoneyAccounts", Cancel);

        var contractor = Guid.CreateVersion7();
        var cipher = new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey });
        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = new NpgsqlCommand(
                """
                INSERT INTO contractors (id, full_name, mobile_number, is_active, created_at) VALUES (@contractor, 'رضا', '09120000022', TRUE, now());
                INSERT INTO bank_transfers (id, iban, paid_on) VALUES (@transfer, @iban, current_date);
                INSERT INTO ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, typed_number, bank_transfer_id)
                VALUES (gen_random_uuid(), @contractor, 'Payment', -100, 'IRR', now(), 1, @transfer);
                """,
                connection);
            command.Parameters.AddWithValue("contractor", contractor);
            command.Parameters.AddWithValue("transfer", Guid.CreateVersion7());
            command.Parameters.AddWithValue("iban", cipher.Encrypt(ContractorApi.Iban));
            await command.ExecuteNonQueryAsync(Cancel);
        }

        // Which account it left was never written down; it goes back and comes again over it, and it is still taken back.
        await migrator.MigrateAsync(cancellationToken: Cancel);
        await migrator.MigrateAsync("20261227011647_MoneyAccounts", Cancel);
        await migrator.MigrateAsync(cancellationToken: Cancel);
        Assert.Null((await db.BankTransfers.AsNoTracking().SingleAsync(Cancel)).MoneyAccountId);
        var old = await db.LedgerEntries.AsNoTracking().SingleAsync(Cancel);
        var now = old.RecordedAt.AddHours(1);
        db.LedgerEntries.Add(old.ReverseTyped("دلیل", 2, now).Value);
        await db.SaveChangesAsync(Cancel);

        var bank = MoneyAccount.Create("ملت", MoneyAccountKind.Bank, Today).Value;
        var transfer = BankTransfer.Create(Iban.Create(ContractorApi.Iban).Value, bank, null, Today, Today).Value;
        db.MoneyAccounts.Add(bank);
        db.BankTransfers.Add(transfer);
        db.LedgerEntries.Add(LedgerEntry.ForTransfer(contractor, LedgerEntryKind.Payment, Money.Rial(100), transfer, 3, now).Value);
        db.MoneyMovements.Add(MoneyMovement.ForPayment(bank, transfer, Money.Rial(100), 1, now));
        await db.SaveChangesAsync(Cancel);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync("20261227011647_MoneyAccounts", Cancel));
        Assert.StartsWith("PaymentsFromAccounts cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
    }

    private static async Task<(Guid Id, string Name)> ContractorAsync(HttpClient client)
    {
        var contractor = await client.CreateContractorAsync(iban: ContractorApi.Iban);
        return (contractor.Id(), contractor.GetProperty("fullName").GetString()!);
    }

    private static async Task<(List<JsonElement> Accounts, List<Guid> Ids, Guid? Last)> OfferedAsync(HttpClient client)
    {
        var answer = await (await client.GetAsync(PaymentAccounts, Cancel)).OkAsync();
        var accounts = answer.GetProperty("accounts").EnumerateArray().ToList();
        var last = answer.GetProperty("lastPaidFrom");
        return (accounts, accounts.Select(account => account.Id()).ToList(), last.ValueKind == JsonValueKind.Null ? null : last.GetGuid());
    }

    private static DateOnly Day(JsonElement row) =>
        DateOnly.Parse(row.GetProperty("occurredOn").GetString()!, System.Globalization.CultureInfo.InvariantCulture);

    private static (long Balance, int Rows) Read(JsonElement account) => (account.Balance(), account.RowCount());

    private static async Task RefusedAsync(HttpResponseMessage response, HttpStatusCode status, string code) =>
        Assert.Equal((status, code), (response.StatusCode, await response.ErrorCode()));

    private static async Task<HttpResponseMessage> OneSavedAsync(IReadOnlyList<HttpResponseMessage> responses)
    {
        var saved = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response != saved))
        {
            await RefusedAsync(refused, HttpStatusCode.Conflict, "ledger.account_changed");
        }

        return saved;
    }
}
