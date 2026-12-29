using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Ledger;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Ledger.MoneyAccountApi;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>
/// The workshop's own bank accounts and its cash (task 7.1, ADR 0093): what is in each is its rows added up. The rules of
/// a row are the Domain's tests; here they pass through the API and the database. Each test adds its own accounts, because
/// the tests of a class share one database, and one clock.
/// </summary>
public sealed class MoneyAccountTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task What_is_in_an_account_is_its_opening_and_every_row_added_up()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = await client.CreateMoneyAccountAsync(100_000_000);
        Assert.Equal((100_000_000, 100_000_000, 1), (bank.Balance(), bank.GetProperty("openingBalance").GetInt64(), bank.RowCount()));
        Assert.Equal(Today.ToString("O", CultureInfo.InvariantCulture), bank.GetProperty("openedOn").GetString());

        await (await client.PostMoneyAsync(bank.Id(), 1, "in", 25_000_000, Today, "فروش حضوری")).OkAsync();
        var after = await (await client.PostMoneyAsync(bank.Id(), 2, "out", 40_000_000, Today, " اجارهٔ دی ")).OkAsync();

        Assert.Equal((85_000_000, 3), (after.Balance(), after.RowCount()));
        Assert.Equal(100_000_000, after.GetProperty("openingBalance").GetInt64());
        Assert.Equal(85_000_000, (await client.GetMoneyAccountAsync(bank.Id())).Balance());

        var rows = await client.GetRowsAsync(bank.Id());
        Assert.Equal(["out", "in", "opening"], rows.Select(row => row.GetProperty("kind").GetString()));
        Assert.Equal([-40_000_000, 25_000_000, 100_000_000], rows.Select(row => row.GetProperty("amount").GetInt64()));
        Assert.Equal([3, 2, 1], rows.Select(row => row.GetProperty("number").GetInt32()));
        Assert.Equal(["اجارهٔ دی", "فروش حضوری", null], rows.Select(row => row.GetProperty("reason").GetString()));
    }

    [Fact]
    public async Task Money_moved_between_two_accounts_leaves_what_the_workshop_has_as_it_was()
    {
        using var client = await factory.CreateClientAsAsync(Role.Owner);
        var bank = await client.CreateMoneyAccountAsync(100_000_000);
        var till = await client.CreateMoneyAccountAsync(2_000_000, "cash", CatalogApi.UniqueName("صندوق"));

        var after = await (await client.PostMoveAsync(bank.Id(), 1, till.Id(), 5_000_000, Today)).OkAsync();

        Assert.Equal((95_000_000, 2), (after.Balance(), after.RowCount()));
        Assert.Equal(7_000_000, (await client.GetMoneyAccountAsync(till.Id())).Balance());

        var side = (await client.GetRowsAsync(bank.Id()))[0];
        var otherSide = (await client.GetRowsAsync(till.Id()))[0];
        Assert.Equal((-5_000_000, 5_000_000), (side.GetProperty("amount").GetInt64(), otherSide.GetProperty("amount").GetInt64()));
        Assert.Equal(till.Id(), side.GetProperty("otherAccount").Id());
        Assert.Equal(bank.GetProperty("name").GetString(), otherSide.GetProperty("otherAccount").GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, side.GetProperty("reason").ValueKind);
    }

    [Fact]
    public async Task A_row_taken_back_stays_beside_the_one_that_says_why()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();
        await (await client.PostMoneyAsync(bank, 1, "out", 40_000_000, Today)).OkAsync();
        var wrong = await client.LastRowAsync(bank);

        var after = await (await client.PostRowBackAsync(bank, wrong, 2, "۴ میلیون بود نه ۴۰")).OkAsync();

        Assert.Equal((100_000_000, 3), (after.Balance(), after.RowCount()));
        var rows = await client.GetRowsAsync(bank);
        Assert.Equal(wrong, rows[0].GetProperty("reverses").GetGuid());
        Assert.Equal("۴ میلیون بود نه ۴۰", rows[0].GetProperty("reason").GetString());
        Assert.Equal(rows[0].Id(), rows[1].GetProperty("reversedBy").GetGuid());

        // On a page that shows only the older of the two, it still says that it was taken back.
        var second = await (await client.GetAsync($"{MoneyAccounts}/{bank}/movements?page=2&pageSize=1", Cancel)).OkAsync();
        Assert.Equal(3, second.GetProperty("totalCount").GetInt32());
        Assert.Equal(rows[0].Id(), Assert.Single(second.GetProperty("items").EnumerateArray()).GetProperty("reversedBy").GetGuid());

        // Not again, and the row that did it neither.
        foreach (var row in new[] { wrong, rows[0].Id() })
        {
            await RefusedAsync(await client.PostRowBackAsync(bank, row, 3), HttpStatusCode.Conflict, "money_account.movement_reversed");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_transfer_taken_back_from_either_account_is_taken_back_in_both(bool fromTheSender)
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();
        var till = (await client.CreateMoneyAccountAsync(kind: "cash")).Id();
        await (await client.PostMoveAsync(bank, 1, till, 5_000_000, Today)).OkAsync();
        var (page, other) = fromTheSender ? (bank, till) : (till, bank);

        await (await client.PostRowBackAsync(page, await client.LastRowAsync(page), (await client.GetMoneyAccountAsync(page)).RowCount())).OkAsync();

        Assert.Equal((100_000_000, 3), Read(await client.GetMoneyAccountAsync(bank)));
        Assert.Equal((0, 2), Read(await client.GetMoneyAccountAsync(till)));

        // The other side is taken back with it, so it is not again from its own page.
        var side = (await client.GetRowsAsync(other))[1].Id();
        await RefusedAsync(
            await client.PostRowBackAsync(other, side, (await client.GetMoneyAccountAsync(other)).RowCount()),
            HttpStatusCode.Conflict,
            "money_account.movement_reversed");
    }

    [Fact]
    public async Task Of_a_transfer_taken_back_on_both_accounts_pages_at_once_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();
        var till = (await client.CreateMoneyAccountAsync(kind: "cash")).Id();
        await (await client.PostMoveAsync(bank, 1, till, 5_000_000, Today)).OkAsync();
        var (side, otherSide) = (await client.LastRowAsync(bank), await client.LastRowAsync(till));

        var responses = await Task.WhenAll(
            client.PostRowBackAsync(bank, side, 2),
            client.PostRowBackAsync(till, otherSide, 1),
            client.PostRowBackAsync(bank, side, 2),
            client.PostRowBackAsync(till, otherSide, 1));

        await OneSavedAsync(responses);
        Assert.Equal((100_000_000, 3), Read(await client.GetMoneyAccountAsync(bank)));
        Assert.Equal((0, 2), Read(await client.GetMoneyAccountAsync(till)));
    }

    [Fact]
    public async Task A_wrong_opening_balance_is_taken_back_and_written_again_on_its_own_day()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = await client.CreateMoneyAccountAsync(10_000_000);
        var opening = await client.LastRowAsync(bank.Id());
        await RefusedAsync(await client.PostOpeningAsync(bank.Id(), 1, 5), HttpStatusCode.Conflict, "money_account.opening_exists");

        factory.Time.Advance(TimeSpan.FromDays(3));
        using var later = await factory.CreateClientAsAsync(Role.Manager);
        var without = await (await later.PostRowBackAsync(bank.Id(), opening, 1, "یک صفر کم بود")).OkAsync();
        Assert.Equal((0, 0), (without.Balance(), without.GetProperty("openingBalance").GetInt64()));

        var after = await (await later.PostOpeningAsync(bank.Id(), 2, 100_000_000)).OkAsync();
        Assert.Equal((100_000_000, 100_000_000), (after.Balance(), after.GetProperty("openingBalance").GetInt64()));
        Assert.Equal(
            bank.GetProperty("openedOn").GetString(),
            (await later.GetRowsAsync(bank.Id()))[0].GetProperty("occurredOn").GetString());
    }

    [Fact]
    public async Task An_account_said_to_be_empty_has_no_row_and_takes_an_opening_later()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var till = await client.CreateMoneyAccountAsync(kind: "cash");
        Assert.Equal((0, 0), (till.Balance(), till.RowCount()));

        // Money that goes out before any came in is written, and says by its number that something is missing.
        Assert.Equal(-300_000, (await (await client.PostMoneyAsync(till.Id(), 0, "out", 300_000, Today)).OkAsync()).Balance());
        Assert.Equal(700_000, (await (await client.PostOpeningAsync(till.Id(), 1, 1_000_000)).OkAsync()).Balance());
    }

    [Fact]
    public async Task What_moved_before_an_account_was_added_is_in_its_opening_already()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();
        factory.Time.Advance(TimeSpan.FromDays(2));
        using var later = await factory.CreateClientAsAsync(Role.Manager);
        var till = (await later.CreateMoneyAccountAsync(1_000_000, "cash")).Id();

        await RefusedAsync(
            await later.PostMoneyAsync(bank, 1, "out", 5, Today.AddDays(-3)), HttpStatusCode.BadRequest, "money_account.occurred_before_opening");

        // The bank was there on that day, and the cash was not.
        await RefusedAsync(
            await later.PostMoveAsync(bank, 1, till, 5, Today.AddDays(-1)), HttpStatusCode.BadRequest, "money_account.occurred_before_opening");
        await (await later.PostMoneyAsync(bank, 1, "out", 5, Today.AddDays(-2))).OkAsync();
    }

    [Fact]
    public async Task A_page_that_did_not_see_the_last_row_is_refused()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();
        var till = (await client.CreateMoneyAccountAsync(kind: "cash")).Id();
        var opening = await client.LastRowAsync(bank);
        await (await client.PostMoneyAsync(bank, 1, "in", 5_000_000, Today)).OkAsync();
        var seen = await client.LastRowAsync(bank);
        await (await client.PostRowBackAsync(bank, seen, 2)).OkAsync();

        foreach (var response in new[]
        {
            await client.PostMoneyAsync(bank, 2, "in", 5_000_000, Today),
            await client.PostMoveAsync(bank, 2, till, 5_000_000, Today),
            await client.PostOpeningAsync(bank, 2, 5_000_000),
            await client.PostRowBackAsync(bank, opening, 2),
            await client.PostRowBackAsync(bank, seen, 2),
        })
        {
            await RefusedAsync(response, HttpStatusCode.Conflict, "money_account.changed");
        }

        Assert.Equal((100_000_000, 3), Read(await client.GetMoneyAccountAsync(bank)));

        // A row in the other account of a transfer makes nothing on this page wrong.
        await (await client.PostMoneyAsync(till, 0, "in", 1_000_000, Today)).OkAsync();
        await (await client.PostMoveAsync(bank, 3, till, 5_000_000, Today)).OkAsync();
        Assert.Equal((6_000_000, 2), Read(await client.GetMoneyAccountAsync(till)));
    }

    [Fact]
    public async Task A_row_saved_at_any_moment_of_another_is_seen_before_that_page_writes_again()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var moment = new CommandMoment();
        using var watched = moment.Watch(factory);
        using var late = watched.CreateClient();
        late.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;

        // 5 Rial is moved from the cash to the bank before the first command of a row written in the bank, then before the
        // second, and so on to the reading that answers it, each time in accounts of their own.
        var saved = new List<bool>();
        do
        {
            var bank = (await client.CreateMoneyAccountAsync(100)).Id();
            var till = (await client.CreateMoneyAccountAsync(100, "cash")).Id();
            moment.Before(saved.Count + 1, async () => await (await client.PostMoveAsync(till, 1, bank, 5, Today)).OkAsync());

            var response = await late.PostMoneyAsync(bank, 1, "in", 1_000, Today);
            if (moment.Command is null)
            {
                break;
            }

            saved.Add(response.StatusCode == HttpStatusCode.OK);
            if (saved[^1])
            {
                // Its page never saw the 5 that came after it, so it may not write as if it had.
                var revision = (await response.Body()).RowCount();
                Assert.Equal(2, revision);
                response = await client.PostMoneyAsync(bank, revision, "in", 5, Today);
            }

            await RefusedAsync(response, HttpStatusCode.Conflict, "money_account.changed");
            Assert.Equal(saved[^1] ? (1_105, 3) : (105, 2), Read(await client.GetMoneyAccountAsync(bank)));
        }
        while (saved.Count < 20);

        // Both were met: another row before this one's save, and one after it.
        Assert.Contains(false, saved);
        Assert.Contains(true, saved);
        Assert.InRange(saved.Count, 2, 19);
    }

    [Fact]
    public async Task A_row_saved_in_the_other_account_at_any_moment_of_a_transfer_never_breaks_it()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var moment = new CommandMoment();
        using var watched = moment.Watch(factory);
        using var late = watched.CreateClient();
        late.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;

        var codes = new List<string?>();
        do
        {
            var bank = (await client.CreateMoneyAccountAsync(100)).Id();
            var till = (await client.CreateMoneyAccountAsync(100, "cash")).Id();
            moment.Before(codes.Count + 1, async () =>
                await (await client.PostMoneyAsync(till, (await client.GetMoneyAccountAsync(till)).RowCount(), "in", 5, Today)).OkAsync());

            var response = await late.PostMoveAsync(bank, 1, till, 20, Today);
            if (moment.Command is null)
            {
                break;
            }

            // Moved whole or not at all, and the 5 is there either way.
            codes.Add(response.StatusCode == HttpStatusCode.OK ? null : await response.ErrorCode());
            var moved = codes[^1] is null ? 20 : 0;
            Assert.Equal(100 - moved, (await client.GetMoneyAccountAsync(bank)).Balance());
            Assert.Equal(105 + moved, (await client.GetMoneyAccountAsync(till)).Balance());
        }
        while (codes.Count < 20);

        // Refused only when it lands between the other account's reading and the save, and then as changed.
        Assert.Contains(null, codes);
        Assert.Contains("money_account.changed", codes);
        Assert.All(codes, code => Assert.True(code is null or "money_account.changed", code));
        Assert.InRange(codes.Count, 2, 19);
    }

    [Fact]
    public async Task Of_rows_sent_at_once_from_pages_of_one_revision_only_one_is_saved()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostMoneyAsync(bank, 1, "out", 10_000_000, Today)));

        await OneSavedAsync(responses);
        Assert.Equal((90_000_000, 2), Read(await client.GetMoneyAccountAsync(bank)));

        var row = await client.LastRowAsync(bank);
        responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostRowBackAsync(bank, row, 2)));

        await OneSavedAsync(responses);
        Assert.Equal((100_000_000, 3), Read(await client.GetMoneyAccountAsync(bank)));
    }

    [Fact]
    public async Task Transfers_the_opposite_ways_at_once_never_lose_money_or_fail()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();
        var till = (await client.CreateMoneyAccountAsync(100_000_000, "cash")).Id();

        // Each locks both accounts; in two orders they would wait for each other and one would be broken off as a failure.
        for (var round = 0; round < 8; round++)
        {
            var (inBank, inTill) = ((await client.GetMoneyAccountAsync(bank)).RowCount(), (await client.GetMoneyAccountAsync(till)).RowCount());
            var responses = await Task.WhenAll(
                client.PostMoveAsync(bank, inBank, till, 3_000_000, Today),
                client.PostMoveAsync(till, inTill, bank, 1_000_000, Today),
                client.PostMoveAsync(bank, inBank, till, 3_000_000, Today),
                client.PostMoveAsync(till, inTill, bank, 1_000_000, Today));

            Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
            foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
            {
                await RefusedAsync(refused, HttpStatusCode.Conflict, "money_account.changed");
            }
        }

        Assert.Equal(
            200_000_000,
            (await client.GetMoneyAccountAsync(bank)).Balance() + (await client.GetMoneyAccountAsync(till)).Balance());
    }

    [Fact]
    public async Task An_account_is_renamed_switched_off_and_on_and_its_money_stays()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();
        var name = CatalogApi.UniqueName("تجارت");

        var renamed = await (await client.PutAsJsonAsync($"{MoneyAccounts}/{bank}", new { name, kind = "cash" }, Cancel)).OkAsync();
        Assert.Equal((MoneyAccount.NormalizeName(name), "cash"), (renamed.GetProperty("name").GetString(), renamed.GetProperty("kind").GetString()));

        var off = await (await client.PostAsync($"{MoneyAccounts}/{bank}/deactivate", null, Cancel)).OkAsync();
        Assert.False(off.GetProperty("isActive").GetBoolean());

        // What is left in a closed account still goes somewhere.
        Assert.Equal(0, (await (await client.PostMoneyAsync(bank, 1, "out", 100_000_000, Today)).OkAsync()).Balance());

        var listed = (await (await client.GetAsync(MoneyAccounts, Cancel)).OkAsync()).EnumerateArray().Single(account => account.Id() == bank);
        Assert.Equal((0, 2), Read(listed));
        Assert.False(listed.GetProperty("isActive").GetBoolean());

        Assert.True((await (await client.PostAsync($"{MoneyAccounts}/{bank}/activate", null, Cancel)).OkAsync()).GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Two_accounts_do_not_have_one_name_however_its_number_is_typed()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var name = CatalogApi.UniqueName("ملی") + " 4521";
        await client.CreateMoneyAccountAsync(name: name);
        var other = (await client.CreateMoneyAccountAsync()).Id();
        var typedAgain = name.Replace("4521", "۴۵۲۱", StringComparison.Ordinal);

        await RefusedAsync(await client.PostMoneyAccountAsync(typedAgain, "bank", 0), HttpStatusCode.Conflict, "money_account.name_taken");
        await RefusedAsync(
            await client.PutAsJsonAsync($"{MoneyAccounts}/{other}", new { name = typedAgain, kind = "bank" }, Cancel),
            HttpStatusCode.Conflict,
            "money_account.name_taken");
    }

    [Fact]
    public async Task What_is_wrong_is_said_beside_its_field()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100)).Id();
        var till = (await client.CreateMoneyAccountAsync(kind: "cash")).Id();
        var row = await client.LastRowAsync(bank);

        foreach (var (response, field, code) in new (Task<HttpResponseMessage>, string, string)[]
        {
            (client.PostMoneyAccountAsync(" ", "bank", 0), "name", "validation.required"),
            (client.PostMoneyAccountAsync(new string('ا', MoneyAccount.NameMaxLength + 1), "bank", 0), "name", "validation.too_long"),
            (client.PostMoneyAccountAsync("ملت", null, 0), "kind", "validation.required"),

            // What is in it is always asked, so an account is never empty by a forgotten box.
            (client.PostMoneyAccountAsync("ملت", "bank", null), "openingBalance", "validation.required"),
            (client.PostMoneyAccountAsync("ملت", "bank", -1), "openingBalance", "validation.too_small"),
            (client.PostMoneyAccountAsync("ملت", "bank", MoneyMovement.MaxAmount + 1), "openingBalance", "ledger.amount_too_large"),
            (client.PostMoneyAsync(bank, 1, "in", 0, Today), "amount", "ledger.amount_not_positive"),
            (client.PostMoneyAsync(bank, 1, "in", MoneyMovement.MaxAmount + 1, Today), "amount", "ledger.amount_too_large"),
            (client.PostMoneyAsync(bank, 1, "in", null, Today), "amount", "validation.required"),
            (client.PostMoneyAsync(bank, 1, null, 5, Today), "kind", "validation.required"),
            (client.PostMoneyAsync(bank, 1, "in", 5, null), "occurredOn", "validation.required"),
            (client.PostMoneyAsync(bank, 1, "in", 5, Today, " "), "reason", "validation.required"),
            (client.PostMoneyAsync(bank, 1, "in", 5, Today, new string('ا', MoneyMovement.ReasonMaxLength + 1)), "reason", "validation.too_long"),
            (client.PostMoneyAsync(bank, null, "in", 5, Today), "revision", "validation.required"),
            (client.PostOpeningAsync(bank, 1, 0), "amount", "ledger.amount_not_positive"),
            (client.PostMoveAsync(bank, 1, null, 5, Today), "toAccountId", "validation.required"),
            (client.PostMoveAsync(bank, 1, bank, 5, Today), "toAccountId", "money_account.same_account"),
            (client.PostMoveAsync(bank, 1, till, 0, Today), "amount", "ledger.amount_not_positive"),
            (client.PostMoveAsync(bank, 1, till, 5, null), "occurredOn", "validation.required"),
            (client.PostRowBackAsync(bank, row, 1, " "), "reason", "validation.required"),
        })
        {
            Assert.Equal((field, code), (field, await (await response).FieldCodeAsync(field)));
        }

        // A kind that is a row's but not one typed by hand.
        foreach (var kind in new[] { "opening", "transfer" })
        {
            Assert.NotNull(await (await client.PostMoneyAsync(bank, 1, kind, 5, Today)).FieldCodeAsync("kind"));
        }

        await RefusedAsync(await client.PostMoneyAsync(bank, 1, "in", 5, Today.AddDays(1)), HttpStatusCode.BadRequest, "money_account.occurred_on_future");
        await RefusedAsync(
            await client.PostMoneyAsync(bank, 1, "in", 5, Today.AddDays(-MoneyMovement.OccurredMaxDaysBack - 1)),
            HttpStatusCode.BadRequest,
            "money_account.occurred_on_too_old");

        // Nothing refused was saved.
        Assert.Equal((100, 1), Read(await client.GetMoneyAccountAsync(bank)));
    }

    [Fact]
    public async Task What_is_not_there_is_not_found()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100)).Id();
        var other = (await client.CreateMoneyAccountAsync(100)).Id();
        var missing = Guid.CreateVersion7();
        var row = await client.LastRowAsync(bank);

        foreach (var response in new[]
        {
            await client.GetAsync($"{MoneyAccounts}/{missing}", Cancel),
            await client.GetAsync($"{MoneyAccounts}/{missing}/movements", Cancel),
            await client.PutAsJsonAsync($"{MoneyAccounts}/{missing}", new { name = "ملت", kind = "bank" }, Cancel),
            await client.PostAsync($"{MoneyAccounts}/{missing}/deactivate", null, Cancel),
            await client.PostMoneyAsync(missing, 0, "in", 5, Today),
            await client.PostOpeningAsync(missing, 0, 5),
            await client.PostMoveAsync(missing, 0, bank, 5, Today),
            await client.PostRowBackAsync(missing, row, 0),
        })
        {
            await RefusedAsync(response, HttpStatusCode.NotFound, "money_account.not_found");
        }

        await RefusedAsync(await client.PostMoveAsync(bank, 1, missing, 5, Today), HttpStatusCode.NotFound, "money_account.other_account_not_found");

        // Another account's row is not in this one.
        await RefusedAsync(await client.PostRowBackAsync(other, row, 1), HttpStatusCode.NotFound, "money_account.movement_not_found");
        await RefusedAsync(await client.PostRowBackAsync(bank, missing, 1), HttpStatusCode.NotFound, "money_account.movement_not_found");
    }

    [Fact]
    public async Task Only_the_owner_and_the_manager_see_or_write_what_the_workshop_has()
    {
        using var manager = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await manager.CreateMoneyAccountAsync(100)).Id();
        var row = await manager.LastRowAsync(bank);
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        using var nobody = factory.CreateBrowserClient();

        foreach (var (client, status) in new[] { (office, HttpStatusCode.Forbidden), (nobody, HttpStatusCode.Unauthorized) })
        {
            foreach (var response in new[]
            {
                await client.GetAsync(MoneyAccounts, Cancel),
                await client.GetAsync($"{MoneyAccounts}/{bank}", Cancel),
                await client.GetAsync($"{MoneyAccounts}/{bank}/movements", Cancel),
                await client.PostMoneyAccountAsync("ملت", "bank", 0),
                await client.PutAsJsonAsync($"{MoneyAccounts}/{bank}", new { name = "ملت", kind = "bank" }, Cancel),
                await client.PostAsync($"{MoneyAccounts}/{bank}/activate", null, Cancel),
                await client.PostAsync($"{MoneyAccounts}/{bank}/deactivate", null, Cancel),
                await client.PostMoneyAsync(bank, 1, "in", 5, Today),
                await client.PostOpeningAsync(bank, 1, 5),
                await client.PostMoveAsync(bank, 1, Guid.CreateVersion7(), 5, Today),
                await client.PostRowBackAsync(bank, row, 1),
            })
            {
                Assert.Equal(status, response.StatusCode);
            }
        }

        Assert.Equal((100, 1), Read(await manager.GetMoneyAccountAsync(bank)));
    }

    [Fact]
    public async Task Each_account_and_row_is_audited_with_who_wrote_it()
    {
        using var client = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Manager));
        var bank = (await client.CreateMoneyAccountAsync(80)).Id();
        var row = await client.LastRowAsync(bank);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var (table, id) in new[] { ("money_accounts", bank), ("money_movements", row) })
        {
            var entry = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == table && e.EntityId == id.ToString(), Cancel);
            Assert.Equal((session.User.Id, AuditAction.Created), (entry.UserId, entry.Action));
        }
    }

    [Theory]
    [InlineData("update money_movements set amount = 1")]
    [InlineData("update money_movements set occurred_on = occurred_on + 1")]
    [InlineData("delete from money_movements")]
    [InlineData("truncate money_movements")]
    public async Task The_database_refuses_to_change_or_delete_a_row(string sql)
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100)).Id();

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));

        Assert.StartsWith("money_movements are never changed", exception.MessageText, StringComparison.Ordinal);
        Assert.Equal(100, (await client.GetMoneyAccountAsync(bank)).Balance());
    }

    [Fact]
    public async Task The_database_refuses_a_row_that_breaks_a_rule()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100)).Id();
        var till = (await client.CreateMoneyAccountAsync(100)).Id();
        var opening = await client.LastRowAsync(bank);
        var otherOpening = await client.LastRowAsync(till);
        var transfer = Guid.CreateVersion7();
        const string TakesBack = "money_movements: a row that takes another back";
        const string NextNumber = "money_movements: a row takes the next number";

        // A row right in all but what each case breaks: the opening taken back, or 5 Rial that came in.
        Row Back() => new(bank, "Opening", -100, 2, Today, Reverses: opening, Reason: "دلیل");
        Row In() => new(bank, "In", 5, 2, Today, Reason: "دلیل");
        Row Side() => new(bank, "Transfer", -5, 2, Today, Transfer: transfer, Other: till);

        foreach (var (row, message) in new[]
        {
            (In() with { Number = 3 }, NextNumber),
            (In() with { Number = 1 }, NextNumber),
            (In() with { Day = Today.AddDays(-1) }, "money_movements: a row is not of a day before"),
            (new Row(bank, "Opening", 5, 2, Today), "money_movements: an account has one opening balance"),
            (new Row(bank, "Opening", 5, 2, Today.AddDays(1)), "money_movements: an opening balance is of the day"),
            (Back() with { Reverses = otherOpening }, TakesBack),
            (Back() with { Amount = -99 }, TakesBack),
            (Back() with { Kind = "In" }, TakesBack),
            (Back() with { Day = Today.AddDays(1) }, TakesBack),
            (Back() with { Minutes = -1 }, TakesBack),

            // Asked as the save ends: a side of a transfer without the other.
            (Side(), "money_movements: a transfer is written, and taken back, in both"),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(row));
            Assert.StartsWith(message, exception.MessageText, StringComparison.Ordinal);
        }

        foreach (var (row, constraint) in new[]
        {
            (In() with { Kind = "Gift" }, "ck_money_movements_kind"),
            (In() with { Amount = 0 }, "ck_money_movements_amount"),
            (In() with { Amount = MoneyMovement.MaxAmount + 1 }, "ck_money_movements_amount"),
            (In() with { Amount = -5 }, "ck_money_movements_sign"),
            (In() with { Kind = "Out", Category = ExpenseCategoryApi.Rent }, "ck_money_movements_sign"),
            (In() with { Currency = "USD" }, "ck_money_movements_currency"),
            (In() with { Reason = null }, "ck_money_movements_reason"),
            (In() with { Category = ExpenseCategoryApi.Rent }, "ck_money_movements_expense_category"),
            (Back() with { Reason = null }, "ck_money_movements_reason"),
            (Side() with { Reason = "دلیل" }, "ck_money_movements_reason"),
            (In() with { Reason = " \t " }, "ck_money_movements_reason_not_blank"),
            (In() with { Transfer = transfer, Other = till }, "ck_money_movements_transfer"),
            (Side() with { Other = null }, "ck_money_movements_transfer"),
            (Side() with { Other = bank }, "ck_money_movements_two_accounts"),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(row));
            Assert.Equal((PostgresErrorCodes.CheckViolation, constraint), (exception.SqlState, exception.ConstraintName));
        }

        // Money that went out names its category, in words too when that says nothing, and is taken back in the same one.
        Row Out() => new(bank, "Out", -5, 2, Today, Category: ExpenseCategoryApi.Rent);
        foreach (var (row, message) in new[]
        {
            (Out() with { Category = null, Reason = "دلیل" }, "money_movements: money that went out names its expense category"),
            (Out() with { Category = ExpenseCategoryApi.Other }, "money_movements: money of the category that says nothing"),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(row));
            Assert.StartsWith(message, exception.MessageText, StringComparison.Ordinal);
        }

        foreach (var category in new Guid?[] { null, ExpenseCategoryApi.Personal })
        {
            var id = Guid.CreateVersion7();
            var exception = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(
                Out() with { Id = id }, new Row(bank, "Out", 5, 3, Today, Reverses: id, Reason: "دلیل", Category: category)));
            Assert.StartsWith("money_movements: a row that takes another back is of the same expense category", exception.MessageText, StringComparison.Ordinal);
        }

        // Two sides that do not agree, in the amount or in the day, are refused as one alone is.
        foreach (var otherSide in new[]
        {
            new Row(till, "Transfer", 4, 2, Today, Transfer: transfer, Other: bank),
            new Row(till, "Transfer", 5, 2, Today.AddDays(1), Transfer: transfer, Other: bank),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(Side(), otherSide));
            Assert.StartsWith("money_movements: a transfer is written", exception.MessageText, StringComparison.Ordinal);
        }

        await (await client.PostMoveAsync(bank, 1, till, 5, Today)).OkAsync();
        var side = await client.LastRowAsync(bank);
        var oneBack = new Row(bank, "Transfer", 5, 3, Today, Reverses: side, Reason: "دلیل", Transfer: transfer, Other: till);
        var notBack = new Row(till, "Transfer", -5, 3, Today, Transfer: transfer, Other: bank);
        var half = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(oneBack, notBack));
        Assert.StartsWith("money_movements: a transfer is written", half.MessageText, StringComparison.Ordinal);

        // A row that takes another back is never taken back itself. Only the trigger says it of a transfer, whose sign says nothing.
        await (await client.PostRowBackAsync(bank, side, 2)).OkAsync();
        var (sideBack, otherSideBack) = (await client.LastRowAsync(bank), await client.LastRowAsync(till));
        var again = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(
            new Row(bank, "Transfer", -5, 4, Today, Reverses: sideBack, Reason: "دلیل", Transfer: transfer, Other: till),
            new Row(till, "Transfer", 5, 4, Today, Reverses: otherSideBack, Reason: "دلیل", Transfer: transfer, Other: bank)));
        Assert.StartsWith(TakesBack, again.MessageText, StringComparison.Ordinal);

        // The right one passes, and only once.
        await InsertAsync(Back() with { Number = 4 });
        var twice = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(Back() with { Number = 5 }));
        Assert.Equal("ix_money_movements_reverses_id", twice.ConstraintName);
    }

    [Fact]
    public async Task The_database_keeps_an_accounts_first_day()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        await client.CreateMoneyAccountAsync(100);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync("update money_accounts set opened_on = opened_on + 1"));

        Assert.StartsWith("money_accounts: the day an account was added never changes", exception.MessageText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_migration_is_not_rolled_back_over_a_row()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).UseSnakeCaseNamingConvention().Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(cancellationToken: Cancel);

        // With none it goes back and comes again.
        await migrator.MigrateAsync("20261226224223_StockPurchaseOnShelf", Cancel);
        await migrator.MigrateAsync(cancellationToken: Cancel);

        var account = MoneyAccount.Create("ملت", MoneyAccountKind.Bank, Today).Value;
        db.MoneyAccounts.Add(account);
        db.MoneyMovements.Add(MoneyMovement.ForOpening(account, Money.Rial(100), 1, factory.Time.GetUtcNow()).Value);
        await db.SaveChangesAsync(Cancel);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync("20261226224223_StockPurchaseOnShelf", Cancel));
        Assert.StartsWith("MoneyAccounts cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
        Assert.Equal(1, await db.MoneyMovements.CountAsync(Cancel));
    }

    private static (long Balance, int Rows) Read(JsonElement account) => (account.Balance(), account.RowCount());

    private static async Task RefusedAsync(HttpResponseMessage response, HttpStatusCode status, string code) =>
        Assert.Equal((status, code), (response.StatusCode, await response.ErrorCode()));

    private static async Task OneSavedAsync(IReadOnlyList<HttpResponseMessage> responses)
    {
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            await RefusedAsync(refused, HttpStatusCode.Conflict, "money_account.changed");
        }
    }

    /// <summary>A row written past the application, as a bug or a hand-written query would.</summary>
    private sealed record Row(
        Guid Account,
        string Kind,
        long Amount,
        int Number,
        DateOnly Day,
        Guid? Reverses = null,
        string? Reason = null,
        Guid? Transfer = null,
        Guid? Other = null,
        string Currency = "IRR",
        int Minutes = 0,
        Guid? Category = null,
        Guid? Id = null);

    /// <summary>Writes the rows in one save.</summary>
    private async Task InsertAsync(params Row[] rows)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        foreach (var row in rows)
        {
            await using var command = new NpgsqlCommand(
                "insert into money_movements (id, account_id, kind, amount, currency, occurred_on, number, recorded_at, reverses_id, reason, transfer_id, other_account_id, expense_category_id) "
                + "values (@id, @account, @kind, @amount, @currency, @day, @number, @recorded, @reverses, @reason, @transfer, @other, @category)",
                connection,
                transaction);
            command.Parameters.AddWithValue("id", row.Id ?? Guid.CreateVersion7());
            command.Parameters.AddWithValue("account", row.Account);
            command.Parameters.AddWithValue("kind", row.Kind);
            command.Parameters.AddWithValue("amount", row.Amount);
            command.Parameters.AddWithValue("currency", row.Currency);
            command.Parameters.AddWithValue("day", row.Day);
            command.Parameters.AddWithValue("number", row.Number);
            command.Parameters.AddWithValue("recorded", factory.Time.GetUtcNow().AddMinutes(row.Minutes));
            command.Parameters.AddWithValue("reverses", (object?)row.Reverses ?? DBNull.Value);
            command.Parameters.AddWithValue("reason", (object?)row.Reason ?? DBNull.Value);
            command.Parameters.AddWithValue("transfer", (object?)row.Transfer ?? DBNull.Value);
            command.Parameters.AddWithValue("other", (object?)row.Other ?? DBNull.Value);
            command.Parameters.AddWithValue("category", (object?)row.Category ?? DBNull.Value);
            await command.ExecuteNonQueryAsync(Cancel);
        }

        await transaction.CommitAsync(Cancel);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
