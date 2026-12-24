using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.Common;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>
/// A contractor's account (ADR 0037): append-only entries, a mistake taken back by a reversal,
/// and the balance added up from the entries. The roadmap's check for 2.4: a reversed entry leaves
/// the balance as before, and both entries stay visible. Work is earned through a checked delivery
/// (task 2.5, ADR 0038; see <see cref="PayLineTests"/>); advances, payments and deductions are typed
/// through the account's own routes (task 2.6, ADR 0039; see <see cref="PaymentTests"/>). Each test
/// makes its own contractor, because the tests of a class share one database.
/// </summary>
public sealed class LedgerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Accounts = LedgerApi.Accounts;

    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task A_reversed_entry_leaves_the_balance_as_before_and_both_entries_stay_visible()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();

        var work = await EarnAsync(client, contractor, 1_200_000);
        Assert.Equal(1_200_000, (await client.GetAccountAsync(contractor)).AssertBalanceAddsUp());

        factory.Time.Advance(TimeSpan.FromMinutes(5));
        var paid = await client.RecordTransferAsync(contractor, "payment", 500_000, Today);
        var payment = paid.LastEntry();
        Assert.Equal(700_000, paid.AssertBalanceAddsUp());

        factory.Time.Advance(TimeSpan.FromMinutes(5));
        var account = await client.ReverseEntryAsync(contractor, payment, " دو بار ثبت شد ");
        var reversal = account.LastEntry();

        Assert.Equal(1_200_000, account.AssertBalanceAddsUp());
        var entries = account.Entries();
        Assert.Equal([work, payment, reversal], entries.Select(entry => entry.GetProperty("id").GetGuid()));

        Assert.Equal("work", entries[0].GetProperty("kind").GetString());
        Assert.Equal(1_200_000, entries[0].GetProperty("amount").GetInt64());
        Assert.Equal(JsonValueKind.Null, entries[0].GetProperty("reversedBy").ValueKind);

        Assert.Equal("payment", entries[1].GetProperty("kind").GetString());
        Assert.Equal(-500_000, entries[1].GetProperty("amount").GetInt64());
        Assert.Equal(reversal, entries[1].GetProperty("reversedBy").GetGuid());
        Assert.Equal(JsonValueKind.Null, entries[1].GetProperty("reverses").ValueKind);
        Assert.Equal(JsonValueKind.Null, entries[1].GetProperty("reason").ValueKind);

        Assert.Equal("payment", entries[2].GetProperty("kind").GetString());
        Assert.Equal(500_000, entries[2].GetProperty("amount").GetInt64());
        Assert.Equal(payment, entries[2].GetProperty("reverses").GetGuid());
        Assert.Equal(JsonValueKind.Null, entries[2].GetProperty("reversedBy").ValueKind);
        Assert.Equal("دو بار ثبت شد", entries[2].GetProperty("reason").GetString());
        // PostgreSQL keeps microseconds, the clock ticks of a tenth of one.
        Assert.Equal(factory.Time.GetUtcNow(), entries[2].GetProperty("recordedAt").GetDateTimeOffset(), TimeSpan.FromMicroseconds(1));
    }

    [Fact]
    public async Task An_account_names_its_contractor_and_with_no_entries_owes_nothing()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var created = await client.CreateContractorAsync();
        var contractor = created.Id();

        var account = await client.GetAccountAsync(contractor);

        Assert.Equal(contractor, account.GetProperty("contractor").GetProperty("id").GetGuid());
        Assert.Equal(created.GetProperty("fullName").GetString(), account.GetProperty("contractor").GetProperty("fullName").GetString());
        Assert.True(account.GetProperty("contractor").GetProperty("isActive").GetBoolean());
        Assert.Equal(0, account.GetProperty("balance").GetInt64());
        Assert.Equal(0, account.GetProperty("revision").GetInt32());
        Assert.Equal(0, account.GetProperty("reworkOutstanding").GetInt32());
        Assert.Empty(account.GetProperty("entries").EnumerateArray());

        // Only the masked IBAN travels with an account, for the payment form (ADR 0039); no other
        // profile detail. This one has none.
        Assert.Equal(["id", "fullName", "isActive", "maskedIban"], account.GetProperty("contractor").EnumerateObject().Select(p => p.Name));
        Assert.Equal(JsonValueKind.Null, account.GetProperty("contractor").GetProperty("maskedIban").ValueKind);
    }

    [Fact]
    public async Task An_advance_beyond_the_work_is_his_debt_and_a_switched_off_contractor_keeps_his_account()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        await client.RecordTransferAsync(contractor, "advance", 3_000_000, Today);
        await EarnAsync(client, contractor, 1_000_000);
        await client.RecordDeductionAsync(contractor, 50_000);

        (await client.PostAsync($"{ContractorApi.Contractors}/{contractor}/deactivate", null, Cancel)).EnsureSuccessStatusCode();

        var account = await client.GetAccountAsync(contractor);
        Assert.False(account.GetProperty("contractor").GetProperty("isActive").GetBoolean());
        Assert.Equal(-2_050_000, account.AssertBalanceAddsUp());
        Assert.Equal(3, account.GetProperty("entries").GetArrayLength());

        // Switched off, he is still paid and charged: he is owed for work done (ADR 0039 point 3).
        await client.RecordTransferAsync(contractor, "payment", 100_000, Today);
        Assert.Equal(-2_200_000, (await client.RecordDeductionAsync(contractor, 50_000)).AssertBalanceAddsUp());
    }

    [Fact]
    public async Task An_account_shows_only_its_own_contractors_entries()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var mine = (await client.CreateContractorAsync()).Id();
        var other = (await client.CreateContractorAsync()).Id();
        var myEntry = await EarnAsync(client, mine, 400_000);
        await EarnAsync(client, other, 900_000);

        var account = await client.GetAccountAsync(mine);

        Assert.Equal(400_000, account.GetProperty("balance").GetInt64());
        Assert.Equal(myEntry, Assert.Single(account.GetProperty("entries").EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task An_unknown_contractor_has_no_account()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var unknown = Guid.CreateVersion7();

        foreach (var response in new[]
        {
            await client.GetAsync($"{Accounts}/{unknown}", Cancel),
            await client.PostTransferAsync(unknown, 0, "payment", 100_000, Today),
            await client.PostDeductionAsync(unknown, 0, 100_000, "دلیل"),
            await client.PostReversalAsync(unknown, Guid.CreateVersion7(), 0, "دلیل"),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("ledger.contractor_not_found", await response.ErrorCode());
        }
    }

    [Fact]
    public async Task Every_staff_role_reads_an_account_and_no_one_else()
    {
        using var operatorClient = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await operatorClient.CreateContractorAsync()).Id();

        foreach (var role in new[] { Role.Owner, Role.Manager, Role.Operator })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync($"{Accounts}/{contractor}", Cancel)).StatusCode);
        }

        using var anonymous = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Accounts}/{contractor}", Cancel)).StatusCode);
    }

    [Fact]
    public async Task An_entry_is_taken_back_once_and_a_reversal_never()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var other = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var payment = (await client.RecordTransferAsync(contractor, "payment", 500_000, Today)).LastEntry();
        var reversal = (await client.ReverseEntryAsync(contractor, payment)).LastEntry();
        var revision = await client.RevisionAsync(contractor);

        async Task<string?> Refused(Guid ofContractor, Guid entry, HttpStatusCode status)
        {
            var response = await client.PostReversalAsync(ofContractor, entry, await client.RevisionAsync(ofContractor), "دلیل");
            Assert.Equal(status, response.StatusCode);
            return await response.ErrorCode();
        }

        Assert.Equal("ledger.entry_reversed", await Refused(contractor, payment, HttpStatusCode.Conflict));
        Assert.Equal("ledger.entry_reversed", await Refused(contractor, reversal, HttpStatusCode.Conflict));
        Assert.Equal("ledger.entry_not_found", await Refused(other, payment, HttpStatusCode.NotFound));
        Assert.Equal("ledger.entry_not_found", await Refused(contractor, Guid.CreateVersion7(), HttpStatusCode.NotFound));
        var deduction = (await client.RecordDeductionAsync(contractor, 100_000)).LastEntry();
        Assert.Equal("validation.required", await (await client.PostReversalAsync(contractor, deduction, revision + 1, " ")).FieldCodeAsync("reason"));

        // Nothing refused was saved.
        var account = await client.GetAccountAsync(contractor);
        Assert.Equal(3, account.GetProperty("entries").GetArrayLength());
        Assert.Equal(-100_000, account.AssertBalanceAddsUp());
    }

    [Fact]
    public async Task Of_two_reversals_of_one_entry_at_the_same_moment_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var payment = (await client.RecordTransferAsync(contractor, "payment", 500_000, Today)).LastEntry();

        // Two pages of the same revision send it at once: one is saved, the other told the account changed.
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.PostReversalAsync(contractor, payment, 1, "دلیل")));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("ledger.account_changed", await refused.ErrorCode());
        }

        var account = await client.GetAccountAsync(contractor);
        Assert.Equal(0, account.AssertBalanceAddsUp());
        Assert.Equal(2, account.GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task A_reversal_is_told_the_account_changed_whichever_moment_another_is_saved_in()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var moment = new CommandMoment();

        // The same API on the same database, its requests' commands watched; its background work is not.
        using var watched = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Jwt:SigningKey", factory.Services.GetRequiredService<IConfiguration>()["Jwt:SigningKey"]);
            builder.ConfigureTestServices(services => services.ConfigureDbContext<AppDbContext>((provider, options) =>
            {
                if (provider.GetRequiredService<IHttpContextAccessor>().HttpContext is not null)
                {
                    options.AddInterceptors(moment);
                }
            }));
        });
        using var late = watched.CreateClient();
        late.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;

        // The other reversal is saved before the first command of this one, then before the second,
        // and so on to its own save, each time in an account of its own.
        var answers = new List<(string Before, string? Code)>();
        do
        {
            var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
            var payment = (await client.RecordTransferAsync(contractor, "payment", 500_000, Today)).LastEntry();
            moment.Before(answers.Count + 1, async () =>
                Assert.Equal(HttpStatusCode.OK, (await client.PostReversalAsync(contractor, payment, 1, "دلیل")).StatusCode));

            var refused = await late.PostReversalAsync(contractor, payment, 1, "دلیل");

            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            answers.Add((Assert.IsType<string>(moment.Command), await refused.ErrorCode()));
            var account = await client.GetAccountAsync(contractor);
            Assert.Equal(0, account.AssertBalanceAddsUp());
            Assert.Equal(2, account.GetProperty("entries").GetArrayLength());
        }
        while (!answers[^1].Before.Contains("INSERT INTO ledger_entries", StringComparison.Ordinal));

        Assert.All(answers, answer => Assert.Equal("ledger.account_changed", answer.Code));
    }

    [Theory]
    [InlineData("update ledger_entries set amount = amount + 1")]
    [InlineData("update ledger_entries set recorded_at = now()")]
    [InlineData("delete from ledger_entries")]
    [InlineData("truncate ledger_entries")]
    public async Task The_database_refuses_to_change_or_delete_an_entry(string sql)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        await client.RecordTransferAsync(contractor, "payment", 300_000, Today);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));

        Assert.StartsWith("ledger_entries", exception.MessageText, StringComparison.Ordinal);
        Assert.Equal(-300_000, (await client.GetAccountAsync(contractor)).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task The_database_refuses_a_reversal_that_does_not_mirror_one_entry_of_its_contractor()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var other = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var payment = (await client.RecordTransferAsync(contractor, "payment", 500_000, Today)).LastEntry();
        var reversed = (await client.RecordDeductionAsync(contractor, 70_000)).LastEntry();
        var reversal = (await client.ReverseEntryAsync(contractor, reversed)).LastEntry();

        // The account holds three typed entries, so the next number is 4; each insert below gives it,
        // so only the rule each one breaks refuses it.
        var now = factory.Time.GetUtcNow();
        Task Reverse(Guid ofContractor, string kind, long amount, Guid takesBack, DateTimeOffset? at = null, string reason = "دلیل") => ExecuteAsync(
            "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, reverses_id, reason, typed_number) "
            + "values (gen_random_uuid(), @contractor, @kind, @amount, 'IRR', @at, @takesBack, @reason, "
            + "(select coalesce(max(typed_number), 0) + 1 from ledger_entries where contractor_id = @contractor))",
            ("contractor", ofContractor),
            ("kind", kind),
            ("amount", amount),
            ("at", at ?? now),
            ("takesBack", takesBack),
            ("reason", reason));

        foreach (var refused in new Func<Task>[]
        {
            () => Reverse(contractor, "Payment", 499_999, payment),         // not the amount negated
            () => Reverse(other, "Payment", 500_000, payment),              // another contractor's entry
            () => Reverse(contractor, "Deduction", 500_000, payment),       // another kind
            () => Reverse(contractor, "Deduction", -70_000, reversal),      // a reversal
            () => Reverse(contractor, "Payment", 500_000, Guid.CreateVersion7()),
            () => Reverse(contractor, "Payment", 500_000, payment, now.AddMinutes(-1)), // before the entry
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(refused);
            Assert.StartsWith("ledger_entries: a reversal", exception.MessageText, StringComparison.Ordinal);
        }

        // A blank reason is no reason.
        var blank = await Assert.ThrowsAsync<PostgresException>(() => Reverse(contractor, "Payment", 500_000, payment, reason: " \t "));
        Assert.Equal("ck_ledger_entries_reason_not_blank", blank.ConstraintName);

        // An entry taken back already: the unique index refuses the second reversal.
        var twice = await Assert.ThrowsAsync<PostgresException>(() => Reverse(contractor, "Deduction", 70_000, reversed));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, twice.SqlState);
        Assert.Equal("ix_ledger_entries_reverses_id", twice.ConstraintName);

        // The one right reversal passes.
        await Reverse(contractor, "Payment", 500_000, payment);
        Assert.Equal(0, (await client.GetAccountAsync(contractor)).AssertBalanceAddsUp());
    }

    [Theory]
    [InlineData("Work", -100, "IRR", "ck_ledger_entries_sign")]
    [InlineData("Payment", 100, "IRR", "ck_ledger_entries_sign")]
    [InlineData("Work", 0, "IRR", "ck_ledger_entries_sign")]
    [InlineData("Opening", 100, "IRR", "ck_ledger_entries_kind")]
    [InlineData("Work", 100, "USD", "ck_ledger_entries_currency")]
    [InlineData("Work", 100, "IRR", "ck_ledger_entries_work_names_delivery")]
    public async Task The_database_refuses_an_entry_whose_sign_kind_or_currency_is_wrong(string kind, long amount, string currency, string constraint)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at) "
            + "values (gen_random_uuid(), @contractor, @kind, @amount, @currency, now())",
            ("contractor", contractor),
            ("kind", kind),
            ("amount", amount),
            ("currency", currency)));

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal(constraint, exception.ConstraintName);
    }

    [Fact]
    public async Task Entries_are_audited_with_their_amount_and_reversal()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        var payment = (await client.RecordTransferAsync(contractor, "payment", 500_000, Today)).LastEntry();
        var reversal = (await client.ReverseEntryAsync(contractor, payment)).LastEntry();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var paymentEntry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "ledger_entries" && e.EntityId == payment.ToString(), Cancel);
        Assert.Equal(AuditAction.Created, paymentEntry.Action);
        Assert.NotNull(paymentEntry.UserId);
        using (var changes = JsonDocument.Parse(paymentEntry.Changes))
        {
            Assert.Equal(contractor, changes.RootElement.GetProperty("contractorId").GetProperty("new").GetGuid());
            Assert.Equal(-500_000, changes.RootElement.GetProperty("amount").GetProperty("new").GetInt64());
            Assert.Equal("Payment", changes.RootElement.GetProperty("kind").GetProperty("new").GetString());
            Assert.Equal(1, changes.RootElement.GetProperty("typedNumber").GetProperty("new").GetInt32());
        }

        var reversalEntry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "ledger_entries" && e.EntityId == reversal.ToString(), Cancel);
        using (var changes = JsonDocument.Parse(reversalEntry.Changes))
        {
            Assert.Equal(payment, changes.RootElement.GetProperty("reversesId").GetProperty("new").GetGuid());
            Assert.Equal("دلیل", changes.RootElement.GetProperty("reason").GetProperty("new").GetString());
        }
    }

    /// <summary>
    /// Earns the contractor <paramref name="rial"/> as the workshop does (task 2.5): one piece issued
    /// at that rate and brought back good. Returns the work entry its check posted.
    /// </summary>
    private async Task<Guid> EarnAsync(HttpClient client, Guid contractor, long rial)
    {
        var workOrder = await client.IssueWorkOrderAsync(1, rial, contractor);
        var check = (await client.RecordDeliveryAsync(workOrder, 1, 1)).DeliveryNumbered(1);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.LedgerEntries.AsNoTracking().Where(e => e.WorkOrderDeliveryId == check).Select(e => e.Id).SingleAsync(Cancel);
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
