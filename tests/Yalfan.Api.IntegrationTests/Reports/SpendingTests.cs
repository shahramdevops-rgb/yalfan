using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Ledger;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Ledger.ExpenseCategoryApi;

namespace Yalfan.Api.IntegrationTests.Reports;

/// <summary>
/// What each month cost (task 7.3b, ADR 0096). The roadmap's check: the totals of a month per category are correct. The
/// report reads every account, so the workshop worked out by hand is the class's only data, in one test.
/// </summary>
public sealed class SpendingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Route = "/panel/reports/spending";

    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task Each_stretch_of_days_matches_the_workshop_worked_out_by_hand()
    {
        // The account every test database begins with would say that all was written since January.
        await ExecuteAsync($"delete from money_accounts where id = '{ApiFactory.BankAccountId}'");
        var day0 = Today;
        Guid bank, till, cloth, akbar, bahram;
        using (var first = await factory.CreateClientAsAsync(Role.Manager))
        {
            var nothing = await ReadAsync(first, day0.AddDays(-30), day0);
            Assert.Equal(JsonValueKind.Null, nothing.GetProperty("recordedSince").ValueKind);
            Assert.Equal((0, 0, 0), Sums(nothing));
            Assert.Empty(Categories(nothing));

            bank = (await first.CreateMoneyAccountAsync(100_000_000)).Id();
            till = (await first.CreateMoneyAccountAsync(10_000_000, "cash")).Id();
            cloth = (await (await first.PostExpenseCategoryAsync(CatalogApi.UniqueName("پارچه"))).OkAsync()).Id();
            akbar = (await first.CreateContractorAsync("اکبر کریمی", iban: ContractorApi.Iban)).Id();
            bahram = (await first.CreateContractorAsync("بهرام بهرامی", iban: ContractorApi.Iban)).Id();
        }

        // Ten days later, so the rows are of days of their own; a login does not last that long.
        factory.Time.Advance(TimeSpan.FromDays(10));
        using var client = await factory.CreateClientAsAsync(Role.Owner);

        // One more account, added only now: the workshop's money is written since the first of them, not since the last.
        await client.CreateMoneyAccountAsync(1_000_000);

        // Day −1: 1,000 to Akbar, sent before the account was added, so it is in his account alone.
        await client.RecordTransferAsync(akbar, "payment", 1_000, day0.AddDays(-1), from: bank);

        // Days 0 to 5. The rent 8,000,000 on the first of them, and 9,000,000 more taken back; cloth 5,000,000 from the bank
        // and 1,500,000 from the cash; 200,000 for «متفرقه» on the last of them; the owner took 3,000,000.
        await Out(bank, 8_000_000, 0, Rent);
        await Out(bank, 9_000_000, 2, Rent);
        await (await client.PostRowBackAsync(bank, await client.LastRowAsync(bank), await RevisionAsync(bank))).OkAsync();
        await Out(bank, 5_000_000, 3, cloth);
        await Out(till, 1_500_000, 4, cloth);
        await Out(till, 200_000, 5, Other, "ناهار");
        await Out(bank, 3_000_000, 5, Personal);

        // To the contractors: 2,000,000 and an advance of 700,000, and 900,000 taken back. A deduction moves no money.
        await client.RecordTransferAsync(akbar, "payment", 2_000_000, day0.AddDays(1), from: bank);
        await client.RecordTransferAsync(bahram, "advance", 700_000, day0.AddDays(5), from: bank);
        var twice = await client.RecordTransferAsync(bahram, "payment", 900_000, day0.AddDays(2), from: bank);
        await client.ReverseEntryAsync(bahram, twice.LastEntry());
        await client.RecordDeductionAsync(akbar, 50_000);

        // Neither is spending, nor lowers it: money moved to the cash, and money that came in.
        await (await client.PostMoveAsync(bank, await RevisionAsync(bank), till, 2_000_000, day0.AddDays(3))).OkAsync();
        await (await client.PostMoneyAsync(bank, await RevisionAsync(bank), "in", 4_000_000, day0.AddDays(3), "پارچه را پس دادیم")).OkAsync();

        // Day 6 on: the rent again, 8,500,000, and 600,000 to Akbar.
        await Out(bank, 8_500_000, 6, Rent);
        await client.RecordTransferAsync(akbar, "payment", 600_000, day0.AddDays(6), from: bank);

        // 8,000,000 + 6,500,000 + 200,000 + 2,700,000 = 17,400,000, and the owner's 3,000,000 apart.
        var month = await ReadAsync(client, day0, day0.AddDays(5));
        Assert.Equal((2_700_000, 0, 17_400_000), Sums(month));
        Assert.Equal(
            [(Rent, "expense", 8_000_000), (cloth, "expense", 6_500_000), (Personal, "personal", 3_000_000), (Other, "other", 200_000)],
            Categories(month));
        Assert.Equal("اجاره", month.GetProperty("categories")[0].GetProperty("name").GetString());
        Assert.Equal(day0, Since(month));

        // The same as what the two accounts say went out in those days.
        var rows = (await client.GetRowsAsync(bank)).Concat(await client.GetRowsAsync(till))
            .Where(row => row.GetProperty("kind").GetString() is "out" or "payment")
            .Where(row => DateOnly.Parse(row.GetProperty("occurredOn").GetString()!, null) <= day0.AddDays(5));
        Assert.Equal(17_400_000 + 3_000_000, -rows.Sum(row => row.GetProperty("amount").GetInt64()));

        var next = await ReadAsync(client, day0.AddDays(6), day0.AddDays(35));
        Assert.Equal((600_000, 0, 9_100_000), Sums(next));
        Assert.Equal([(Rent, "expense", 8_500_000)], Categories(next));

        var before = await ReadAsync(client, day0.AddDays(-30), day0.AddDays(-1));
        Assert.Equal((1_000, 0, 1_000), Sums(before));
        Assert.Equal(day0, Since(before));

        // One switched off is still what the money went on, under the name it has now.
        await (await client.SwitchExpenseCategoryAsync(cloth, on: false)).OkAsync();
        var renamed = ExpenseCategory.NormalizeName(CatalogApi.UniqueName("پارچه و زیپ"));
        await (await client.RenameExpenseCategoryAsync(cloth, renamed)).OkAsync();
        var again = (await ReadAsync(client, day0, day0.AddDays(5))).GetProperty("categories")[1];
        Assert.Equal((cloth, renamed), (again.Id(), again.GetProperty("name").GetString()));

        // Typed before there were categories: it says only that money went out, and it was spent all the same.
        await ExecuteAsync(
            "set session_replication_role = replica; "
            + "insert into money_movements (id, account_id, kind, amount, currency, occurred_on, number, recorded_at, reason) "
            + $"values (gen_random_uuid(), '{bank}', 'Out', -70000, 'IRR', '{day0.AddDays(1):yyyy-MM-dd}', 1000, now(), 'اجارهٔ آذر')");
        Assert.Equal((2_700_000, 70_000, 17_470_000), Sums(await ReadAsync(client, day0, day0.AddDays(5))));

        async Task Out(Guid account, long amount, int day, Guid category, string? reason = null) =>
            await (await client.PostMoneyAsync(account, await RevisionAsync(account), "out", amount, day0.AddDays(day), reason, category)).OkAsync();

        async Task<int> RevisionAsync(Guid account) => (await client.GetMoneyAccountAsync(account)).RowCount();
    }

    [Fact]
    public async Task Only_the_owner_and_the_manager_read_it()
    {
        var address = Address(Today, Today);
        foreach (var (role, status) in new[]
        {
            (Role.Owner, HttpStatusCode.OK), (Role.Manager, HttpStatusCode.OK), (Role.Operator, HttpStatusCode.Forbidden),
        })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            Assert.Equal(status, (await staff.GetAsync(address, Cancel)).StatusCode);
        }

        using var nobody = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.GetAsync(address, Cancel)).StatusCode);
    }

    [Fact]
    public async Task The_days_are_asked_in_order_and_a_year_of_them_at_most()
    {
        using var client = await factory.CreateClientAsAsync(Role.Owner);

        foreach (var (address, field, code) in new[]
        {
            ($"{Route}?to={Today:yyyy-MM-dd}", "from", "validation.required"),
            ($"{Route}?from={Today:yyyy-MM-dd}", "to", "validation.required"),
            (Address(Today, Today.AddDays(-1)), "to", "validation.invalid"),
            (Address(Today, Today.AddDays(366)), "to", "validation.invalid"),
        })
        {
            Assert.Equal((address, code), (address, await (await client.GetAsync(address, Cancel)).FieldCodeAsync(field)));
        }

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Address(Today, Today.AddDays(365)), Cancel)).StatusCode);
    }

    private static string Address(DateOnly from, DateOnly to) => $"{Route}?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    private static async Task<JsonElement> ReadAsync(HttpClient client, DateOnly from, DateOnly to) =>
        await (await client.GetAsync(Address(from, to), Cancel)).OkAsync();

    private static (long Contractors, long Uncategorised, long Total) Sums(JsonElement spending) =>
        (spending.GetProperty("contractors").GetInt64(), spending.GetProperty("uncategorised").GetInt64(), spending.GetProperty("total").GetInt64());

    private static List<(Guid Id, string? Kind, long Amount)> Categories(JsonElement spending) =>
        [.. spending.GetProperty("categories").EnumerateArray()
            .Select(category => (category.Id(), category.GetProperty("kind").GetString(), category.GetProperty("amount").GetInt64()))];

    private static DateOnly Since(JsonElement spending) => DateOnly.Parse(spending.GetProperty("recordedSince").GetString()!, null);

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
