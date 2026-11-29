using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.Ledger;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Ledger;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>
/// A contractor's account (ADR 0037): append-only entries, a mistake taken back by a reversal,
/// and the balance added up from the entries. The roadmap's check for 2.4: a reversed entry leaves
/// the balance as before, and both entries stay visible. Work is earned through a checked delivery
/// (task 2.5, ADR 0038; see <see cref="PayLineTests"/>); the entries typed in the account come with
/// task 2.6, so the tests save those as its use cases will, through the Domain. Each test makes its
/// own contractor, because the tests of a class share one database.
/// </summary>
public sealed class LedgerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Accounts = "/panel/ledger/contractors";

    [Fact]
    public async Task A_reversed_entry_leaves_the_balance_as_before_and_both_entries_stay_visible()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();

        var work = await EarnAsync(client, contractor, 1_200_000);
        Assert.Equal(1_200_000, (await GetAsync(client, contractor)).GetProperty("balance").GetInt64());

        factory.Time.Advance(TimeSpan.FromMinutes(5));
        var payment = await PostAsync(contractor, LedgerEntryKind.Payment, 500_000);
        Assert.Equal(700_000, (await GetAsync(client, contractor)).GetProperty("balance").GetInt64());

        factory.Time.Advance(TimeSpan.FromMinutes(5));
        var reversal = await ReverseAsync(contractor, payment, " دو بار ثبت شد ");

        var account = await GetAsync(client, contractor);
        Assert.Equal(1_200_000, account.GetProperty("balance").GetInt64());
        var entries = account.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal([work, payment, reversal.Id], entries.Select(entry => entry.GetProperty("id").GetGuid()));

        Assert.Equal("work", entries[0].GetProperty("kind").GetString());
        Assert.Equal(1_200_000, entries[0].GetProperty("amount").GetInt64());
        Assert.Equal(JsonValueKind.Null, entries[0].GetProperty("reversedBy").ValueKind);

        Assert.Equal("payment", entries[1].GetProperty("kind").GetString());
        Assert.Equal(-500_000, entries[1].GetProperty("amount").GetInt64());
        Assert.Equal(reversal.Id, entries[1].GetProperty("reversedBy").GetGuid());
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

        var account = await GetAsync(client, contractor);

        Assert.Equal(contractor, account.GetProperty("contractor").GetProperty("id").GetGuid());
        Assert.Equal(created.GetProperty("fullName").GetString(), account.GetProperty("contractor").GetProperty("fullName").GetString());
        Assert.True(account.GetProperty("contractor").GetProperty("isActive").GetBoolean());
        Assert.Equal(0, account.GetProperty("balance").GetInt64());
        Assert.Empty(account.GetProperty("entries").EnumerateArray());

        // No IBAN or other profile detail travels with an account.
        Assert.Equal(["id", "fullName", "isActive"], account.GetProperty("contractor").EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task An_advance_beyond_the_work_is_his_debt_and_a_switched_off_contractor_keeps_his_account()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync()).Id();
        await PostAsync(contractor, LedgerEntryKind.Advance, 3_000_000);
        await EarnAsync(client, contractor, 1_000_000);
        await PostAsync(contractor, LedgerEntryKind.Deduction, 50_000);

        (await client.PostAsync($"{ContractorApi.Contractors}/{contractor}/deactivate", null, Cancel)).EnsureSuccessStatusCode();

        var account = await GetAsync(client, contractor);
        Assert.False(account.GetProperty("contractor").GetProperty("isActive").GetBoolean());
        Assert.Equal(-2_050_000, account.GetProperty("balance").GetInt64());
        Assert.Equal(3, account.GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task An_account_shows_only_its_own_contractors_entries()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var mine = (await client.CreateContractorAsync()).Id();
        var other = (await client.CreateContractorAsync()).Id();
        var myEntry = await EarnAsync(client, mine, 400_000);
        await EarnAsync(client, other, 900_000);

        var account = await GetAsync(client, mine);

        Assert.Equal(400_000, account.GetProperty("balance").GetInt64());
        Assert.Equal(myEntry, Assert.Single(account.GetProperty("entries").EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task An_unknown_contractor_has_no_account()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var response = await client.GetAsync($"{Accounts}/{Guid.CreateVersion7()}", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("ledger.contractor_not_found", await response.ErrorCode());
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
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var other = (await client.CreateContractorAsync()).Id();
        var payment = await PostAsync(contractor, LedgerEntryKind.Payment, 500_000);
        var reversal = await ReverseAsync(contractor, payment, "دلیل");

        Assert.Equal(LedgerErrors.EntryReversed, await TryReverseAsync(contractor, payment, "دلیل"));
        Assert.Equal(LedgerErrors.EntryReversed, await TryReverseAsync(contractor, reversal.Id, "دلیل"));
        Assert.Equal(LedgerErrors.EntryNotFound, await TryReverseAsync(other, payment, "دلیل"));
        Assert.Equal(LedgerErrors.EntryNotFound, await TryReverseAsync(contractor, Guid.CreateVersion7(), "دلیل"));
        var deduction = await PostAsync(contractor, LedgerEntryKind.Deduction, 100_000);
        Assert.Equal(LedgerErrors.ReasonRequired, await TryReverseAsync(contractor, deduction, " "));

        // Nothing refused was saved.
        Assert.Equal(3, (await GetAsync(client, contractor)).GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task Of_two_reversals_of_one_entry_at_the_same_moment_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var payment = await PostAsync(contractor, LedgerEntryKind.Payment, 500_000);

        // Both pages ask first and find no reversal; then both save.
        await using var firstScope = factory.Services.CreateAsyncScope();
        await using var secondScope = factory.Services.CreateAsyncScope();
        var first = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var second = secondScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True((await LedgerRecords.ReverseAsync(first, contractor, payment, "دلیل", factory.Time.GetUtcNow(), Cancel)).IsSuccess);
        Assert.True((await LedgerRecords.ReverseAsync(second, contractor, payment, "دلیل", factory.Time.GetUtcNow(), Cancel)).IsSuccess);

        await first.SaveChangesAsync(Cancel);
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync(Cancel));

        var violation = Assert.IsType<PostgresException>(refused.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, violation.SqlState);
        Assert.Equal("ix_ledger_entries_reverses_id", violation.ConstraintName);
        var account = await GetAsync(client, contractor);
        Assert.Equal(0, account.GetProperty("balance").GetInt64());
        Assert.Equal(2, account.GetProperty("entries").GetArrayLength());
    }

    [Theory]
    [InlineData("update ledger_entries set amount = amount + 1")]
    [InlineData("update ledger_entries set recorded_at = now()")]
    [InlineData("delete from ledger_entries")]
    [InlineData("truncate ledger_entries")]
    public async Task The_database_refuses_to_change_or_delete_an_entry(string sql)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        await PostAsync(contractor, LedgerEntryKind.Payment, 300_000);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));

        Assert.StartsWith("ledger_entries", exception.MessageText, StringComparison.Ordinal);
        Assert.Equal(-300_000, (await GetAsync(client, contractor)).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task The_database_refuses_a_reversal_that_does_not_mirror_one_entry_of_its_contractor()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var other = (await client.CreateContractorAsync()).Id();
        var payment = await PostAsync(contractor, LedgerEntryKind.Payment, 500_000);
        var reversed = await PostAsync(contractor, LedgerEntryKind.Deduction, 70_000);
        var reversal = (await ReverseAsync(contractor, reversed, "دلیل")).Id;

        var now = factory.Time.GetUtcNow();
        Task Reverse(Guid ofContractor, string kind, long amount, Guid takesBack, DateTimeOffset? at = null, string reason = "دلیل") => ExecuteAsync(
            "insert into ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, reverses_id, reason) "
            + "values (gen_random_uuid(), @contractor, @kind, @amount, 'IRR', @at, @takesBack, @reason)",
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

        // The one right reversal passes.
        await Reverse(contractor, "Payment", 500_000, payment);
        Assert.Equal(0, (await GetAsync(client, contractor)).GetProperty("balance").GetInt64());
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
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = (await client.CreateContractorAsync()).Id();
        var payment = await PostAsync(contractor, LedgerEntryKind.Payment, 500_000);
        var reversal = (await ReverseAsync(contractor, payment, "دلیل")).Id;

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var paymentEntry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "ledger_entries" && e.EntityId == payment.ToString(), Cancel);
        Assert.Equal(AuditAction.Created, paymentEntry.Action);
        using (var changes = JsonDocument.Parse(paymentEntry.Changes))
        {
            Assert.Equal(contractor, changes.RootElement.GetProperty("contractorId").GetProperty("new").GetGuid());
            Assert.Equal(-500_000, changes.RootElement.GetProperty("amount").GetProperty("new").GetInt64());
            Assert.Equal("Payment", changes.RootElement.GetProperty("kind").GetProperty("new").GetString());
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

    /// <summary>Saves an entry typed in the account (an advance, a payment, a deduction) as the use cases of 2.6 will, at the fixture's clock.</summary>
    private async Task<Guid> PostAsync(Guid contractor, LedgerEntryKind kind, long rial)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = LedgerEntry.ForContractor(contractor, kind, Money.Rial(rial), factory.Time.GetUtcNow()).Value;
        db.LedgerEntries.Add(entry);
        await db.SaveChangesAsync(Cancel);
        return entry.Id;
    }

    private async Task<Error?> TryReverseAsync(Guid contractor, Guid entry, string reason)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reversal = await LedgerRecords.ReverseAsync(db, contractor, entry, reason, factory.Time.GetUtcNow(), Cancel);
        if (reversal.IsFailure)
        {
            return reversal.Error;
        }

        await db.SaveChangesAsync(Cancel);
        return null;
    }

    private async Task<LedgerEntry> ReverseAsync(Guid contractor, Guid entry, string reason)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reversal = await LedgerRecords.ReverseAsync(db, contractor, entry, reason, factory.Time.GetUtcNow(), Cancel);
        await db.SaveChangesAsync(Cancel);
        return reversal.Value;
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, Guid contractor)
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
