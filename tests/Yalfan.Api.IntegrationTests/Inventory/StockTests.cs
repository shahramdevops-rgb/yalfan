using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Inventory;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Inventory.MaterialApi;

namespace Yalfan.Api.IntegrationTests.Inventory;

/// <summary>
/// What was bought and counted of a material, and what there is of it (task 6.2, ADR 0004). The rules of the reckoning
/// are the Domain's tests; here they pass through the API and the database. Each test makes its own material, because
/// the tests of a class share one database, and one clock.
/// </summary>
public sealed class StockTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task A_count_and_a_purchase_make_the_stock_and_the_next_count_says_what_was_used()
    {
        var (client, material) = await MetresAsync();
        using var first = client;
        Assert.Null((await client.GetStockAsync(material)).OnHand());

        await client.CountAsync(material, 80);
        Assert.Equal(130.5m, (await client.PurchaseAsync(material, 50.5m, Today)).OnHand());
        factory.Time.Advance(TimeSpan.FromDays(7));
        using var later = await factory.CreateClientAsAsync(Role.Operator);
        await later.CountAsync(material, 95);

        var stock = await later.GetStockAsync(material);
        Assert.Equal("metre", stock.GetProperty("unit").GetString());
        Assert.Equal(95, stock.OnHand());
        Assert.Equal(Today, Day(stock, "countedOn"));
        Assert.Equal(0, stock.GetProperty("boughtSince").GetDecimal());
        Assert.Equal(3, stock.Revision());

        var rows = stock.Movements();
        Assert.Equal(["count", "purchase", "count"], rows.Select(row => row.GetProperty("kind").GetString()));
        Assert.Equal([80, 50.5m, 95], rows.Select(row => row.GetProperty("amount").GetDecimal()));
        Assert.Equal([null, null, 35.5m], rows.Select(row => Number(row, "used")));
        Assert.Equal(Today.AddDays(-7), Day(rows[1], "occurredOn"));
    }

    [Fact]
    public async Task A_purchase_that_came_before_the_last_count_does_not_raise_the_stock()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        await client.CountAsync(material, 80);

        var stock = await client.PurchaseAsync(material, 50, Today.AddDays(-1));

        Assert.Equal(80, stock.OnHand());
        Assert.Equal(0, stock.GetProperty("boughtSince").GetDecimal());
    }

    [Fact]
    public async Task A_purchase_put_right_after_the_count_of_its_day_says_whether_the_count_has_it()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        var wrong = (await client.PurchaseAsync(material, 500, Today)).LastMovement();
        await client.CountAsync(material, 120);
        await client.TakeBackAsync(material, wrong);

        // Never guessed: without the answer it is refused, and nothing is saved.
        var refused = await client.PostPurchaseAsync(material, 3, 50, Today, onShelfAtCount: null);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("inventory.on_shelf_unanswered", await refused.ErrorCode());
        Assert.Equal(3, (await client.GetStockAsync(material)).Revision());

        var stock = await client.PurchaseAsync(material, 50, Today, onShelf: true);
        Assert.Equal(120, stock.OnHand());
        Assert.True(stock.Movements()[^1].GetProperty("onShelfAtCount").GetBoolean());

        // The row that takes it back repeats the answer, or the database refuses it; the page is told of it once.
        stock = await client.TakeBackAsync(material, stock.LastMovement());
        Assert.True(stock.Movements()[^2].GetProperty("onShelfAtCount").GetBoolean());
        Assert.Equal(JsonValueKind.Null, stock.Movements()[^1].GetProperty("onShelfAtCount").ValueKind);

        stock = await client.PurchaseAsync(material, 50, Today, onShelf: false);
        Assert.Equal(170, stock.OnHand());
        Assert.False(stock.Movements()[^1].GetProperty("onShelfAtCount").GetBoolean());

        // Of another day it is not asked, and an answer sent all the same is not kept.
        stock = await client.PurchaseAsync(material, 10, Today.AddDays(-1), onShelf: true);
        Assert.Equal(170, stock.OnHand());
        Assert.Equal(JsonValueKind.Null, stock.Movements()[^1].GetProperty("onShelfAtCount").ValueKind);
    }

    [Fact]
    public async Task An_answer_about_a_count_taken_back_is_not_moved_to_an_earlier_count_of_that_day()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        await client.CountAsync(material, 100);
        var second = (await client.CountAsync(material, 150)).LastMovement();
        var stock = await client.PurchaseAsync(material, 50, Today, onShelf: true);
        Assert.Equal(150, stock.OnHand());
        Assert.Equal(150, Number(stock.Movements()[1], "onHandWithout"));

        stock = await client.TakeBackAsync(material, second);

        // Bought since the first count, which it was never asked about, and the row no longer says a count has it.
        Assert.Equal(150, stock.OnHand());
        Assert.Equal(50, stock.GetProperty("boughtSince").GetDecimal());
        Assert.Equal(JsonValueKind.Null, stock.Movements()[2].GetProperty("onShelfAtCount").ValueKind);
    }

    [Fact]
    public async Task Each_row_says_what_there_would_be_were_it_taken_back()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        await client.CountAsync(material, 80);
        await client.PurchaseAsync(material, 50, Today);
        await client.CountAsync(material, 9);
        var stock = await client.PurchaseAsync(material, 20, Today);
        Assert.Equal(29, stock.OnHand());
        Assert.Equal([29, 29, 150, 9], stock.Movements().Select(row => Number(row, "onHandWithout")));

        stock = await client.TakeBackAsync(material, stock.Movements()[2].GetProperty("id").GetGuid());

        Assert.Equal(150, stock.OnHand());
        Assert.Equal([null, 100, null, 130, null], stock.Movements().Select(row => Number(row, "onHandWithout")));
    }

    [Fact]
    public async Task A_row_taken_back_stays_beside_the_one_that_says_why()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        await client.CountAsync(material, 80);
        var purchase = (await client.PurchaseAsync(material, 500, Today)).LastMovement();

        var stock = await client.TakeBackAsync(material, purchase, " یک صفر زیادی زدم ");

        Assert.Equal(80, stock.OnHand());
        var rows = stock.Movements();
        Assert.Equal(3, rows.Count);
        Assert.Equal(rows[2].GetProperty("id").GetGuid(), rows[1].GetProperty("reversedBy").GetGuid());
        Assert.Equal(purchase, rows[2].GetProperty("reverses").GetGuid());
        Assert.Equal("یک صفر زیادی زدم", rows[2].GetProperty("reason").GetString());
        Assert.Equal(500, rows[2].GetProperty("amount").GetDecimal());

        foreach (var again in new[] { purchase, stock.LastMovement() })
        {
            var refused = await client.PostTakeBackAsync(material, again, 3, "دوباره");
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("inventory.movement_reversed", await refused.ErrorCode());
        }
    }

    [Fact]
    public async Task A_page_that_did_not_see_the_last_row_or_the_unit_is_refused()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        var count = (await client.CountAsync(material, 80)).LastMovement();

        foreach (var stale in new[]
        {
            await client.PostPurchaseAsync(material, 0, 50, Today),
            await client.PostCountAsync(material, 0, 50),
            await client.PostTakeBackAsync(material, count, 0, "دلیل"),
            await client.PostCountAsync(material, 2, 50),
            await client.PostPurchaseAsync(material, 1, 50, Today, "roll"),
            await client.PostCountAsync(material, 1, 50, "roll"),
        })
        {
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            Assert.Equal("inventory.stock_changed", await stale.ErrorCode());
        }

        Assert.Equal(1, (await client.GetStockAsync(material)).Revision());
    }

    [Fact]
    public async Task Of_purchases_sent_at_once_from_pages_of_one_revision_only_one_is_saved()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        await client.CountAsync(material, 80);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostPurchaseAsync(material, 1, 50, Today)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("inventory.stock_changed", await refused.ErrorCode());
        }

        Assert.Equal(130, (await client.GetStockAsync(material)).OnHand());
    }

    [Fact]
    public async Task Of_reversals_sent_at_once_only_one_is_saved()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        await client.CountAsync(material, 80);
        var purchase = (await client.PurchaseAsync(material, 50, Today)).LastMovement();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostTakeBackAsync(material, purchase, 2, "دو بار ثبت شد")));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("inventory.stock_changed", await refused.ErrorCode());
        }

        Assert.Equal(80, (await client.GetStockAsync(material)).OnHand());
    }

    [Fact]
    public async Task The_unit_is_kept_while_a_row_stands_in_it_and_free_once_every_one_is_taken_back()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        var count = (await client.CountAsync(material, 3)).LastMovement();

        var refused = await PutUnitAsync(client, material, "roll");
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("inventory.unit_in_use", await refused.ErrorCode());

        // The name and the low level are still the material's to change.
        Assert.Equal(HttpStatusCode.OK, (await PutUnitAsync(client, material, "metre", 12.5m)).StatusCode);

        await client.TakeBackAsync(material, count, "طاقه بود، نه متر");
        Assert.Equal(HttpStatusCode.OK, (await PutUnitAsync(client, material, "roll")).StatusCode);

        var response = await client.PostCountAsync(material, 2, 3, "roll");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stock = await response.Body();
        Assert.Equal("roll", stock.GetProperty("unit").GetString());
        Assert.Equal(3, stock.OnHand());
        Assert.Equal(["metre", "metre", "roll"], stock.Movements().Select(row => row.GetProperty("unit").GetString()));
    }

    [Fact]
    public async Task The_list_shows_what_there_is_of_each_and_the_day_it_was_counted()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var word = CatalogApi.UniqueName("آستر").Replace(" ", "ـ", StringComparison.Ordinal) + "ـ";
        var counted = (await client.CreateMaterialAsync($"الف {word}", "metre", 20)).Id();
        await client.CreateMaterialAsync($"ب {word}", "metre");
        await client.CountAsync(counted, 80);
        await client.PurchaseAsync(counted, 50, Today);

        var items = (await (await client.GetAsync($"{Materials}?search={Uri.EscapeDataString(word)}", Cancel)).Body())
            .GetProperty("items").EnumerateArray().ToList();

        Assert.Equal([130, null], items.Select(StockApi.OnHand));
        Assert.Equal(Today, Day(items[0], "countedOn"));
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("countedOn").ValueKind);
        Assert.Equal(20, items[0].GetProperty("lowLevel").GetDecimal());
    }

    [Fact]
    public async Task What_is_running_out_is_what_was_counted_in_use_and_below_its_low_level()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        async Task<Guid> Material(string name, decimal? lowLevel, decimal? counted)
        {
            var id = (await client.CreateMaterialAsync(CatalogApi.UniqueName(name), "metre", lowLevel)).Id();
            if (counted is { } amount)
            {
                await client.CountAsync(id, amount);
            }

            return id;
        }

        var low = await Material("پارچه", 20, 19.5m);
        var gone = await Material("آستر", 20, 0);
        var enough = await Material("زیپ", 20, 20);
        var notWatched = await Material("نخ", null, 0);
        var notCounted = await Material("چسب", 20, null);
        var switchedOff = await Material("کش", 20, 1);
        await client.PostAsync($"{Materials}/{switchedOff}/deactivate", null, Cancel);
        var boughtSince = await Material("لایی", 20, 5);
        await client.PurchaseAsync(boughtSince, 30, Today);

        var response = await client.GetAsync("/panel/inventory/low", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rows = (await response.Body()).EnumerateArray().ToList();

        // Other tests of the class leave their own; these two are here, in the alphabet's order, and the rest is not.
        var ids = rows.Select(row => row.Id()).ToList();
        Assert.Equal([gone, low], ids.Where(id => id == low || id == gone));
        Assert.Empty(ids.Intersect([enough, notWatched, notCounted, switchedOff, boughtSince]));
        var row = rows.Single(each => each.Id() == low);
        Assert.Equal(19.5m, row.OnHand());
        Assert.Equal(Today, Day(row, "countedOn"));
    }

    [Fact]
    public async Task A_switched_off_materials_stock_is_still_put_right()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        var purchase = (await client.PurchaseAsync(material, 500, Today)).LastMovement();
        await client.PostAsync($"{Materials}/{material}/deactivate", null, Cancel);

        await client.TakeBackAsync(material, purchase);

        Assert.Equal(12.5m, (await client.CountAsync(material, 12.5m)).OnHand());
    }

    [Fact]
    public async Task What_is_wrong_is_said_beside_its_field()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        var movement = (await client.CountAsync(material, 80)).LastMovement();

        Assert.Equal("inventory.amount_out_of_range", await (await client.PostPurchaseAsync(material, 1, 0, Today)).FieldCodeAsync("amount"));
        Assert.Equal("inventory.amount_out_of_range", await (await client.PostPurchaseAsync(material, 1, -5, Today)).FieldCodeAsync("amount"));
        Assert.Equal("inventory.amount_out_of_range", await (await client.PostPurchaseAsync(material, 1, 1_000_001, Today)).FieldCodeAsync("amount"));
        Assert.Equal("inventory.count_out_of_range", await (await client.PostCountAsync(material, 1, -1)).FieldCodeAsync("amount"));
        Assert.Equal("inventory.count_out_of_range", await (await client.PostCountAsync(material, 1, 1_000_001)).FieldCodeAsync("amount"));
        Assert.Equal("quantity.too_precise", await (await client.PostPurchaseAsync(material, 1, 2.555m, Today)).FieldCodeAsync("amount"));
        Assert.Equal("quantity.too_precise", await (await client.PostCountAsync(material, 1, 2.5m, "piece")).FieldCodeAsync("amount"));
        Assert.Equal("inventory.unit_unknown", await (await client.PostCountAsync(material, 1, 2.5m, "gallon")).FieldCodeAsync("unit"));
        Assert.Equal("inventory.unit_unknown", await (await client.PostPurchaseAsync(material, 1, 2.5m, Today, null)).FieldCodeAsync("unit"));
        Assert.Equal("validation.required", await (await client.PostPurchaseAsync(material, 1, null, Today)).FieldCodeAsync("amount"));
        Assert.Equal("validation.required", await (await client.PostCountAsync(material, 1, null)).FieldCodeAsync("amount"));
        Assert.Equal("validation.required", await (await client.PostPurchaseAsync(material, 1, 5, null)).FieldCodeAsync("receivedOn"));
        Assert.Equal("validation.required", await (await client.PostPurchaseAsync(material, null, 5, Today)).FieldCodeAsync("revision"));
        Assert.Equal("validation.too_small", await (await client.PostCountAsync(material, -1, 5)).FieldCodeAsync("revision"));
        Assert.Equal("validation.required", await (await client.PostTakeBackAsync(material, movement, 1, "  ")).FieldCodeAsync("reason"));
        Assert.Equal(
            "validation.too_long",
            await (await client.PostTakeBackAsync(material, movement, 1, new string('ا', StockMovement.ReasonMaxLength + 1))).FieldCodeAsync("reason"));

        foreach (var (day, code) in new[]
        {
            (Today.AddDays(1), "inventory.received_on_future"),
            (Today.AddDays(-StockMovement.ReceivedMaxDaysBack - 1), "inventory.received_on_too_old"),
        })
        {
            var refused = await client.PostPurchaseAsync(material, 1, 5, day);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(code, await refused.ErrorCode());
        }

        // Nothing refused was saved.
        Assert.Equal(1, (await client.GetStockAsync(material)).Revision());
    }

    [Fact]
    public async Task What_is_not_there_is_not_found()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        var movement = (await client.CountAsync(material, 80)).LastMovement();
        var missing = Guid.CreateVersion7();

        foreach (var response in new[]
        {
            await client.GetAsync($"{Materials}/{missing}/stock", Cancel),
            await client.PostPurchaseAsync(missing, 0, 5, Today),
            await client.PostCountAsync(missing, 0, 5),
            await client.PostTakeBackAsync(missing, movement, 0, "دلیل"),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("inventory.material_not_found", await response.ErrorCode());
        }

        // Another material's row is not in this one's stock.
        var other = (await client.CreateMaterialAsync(unit: "metre")).Id();
        foreach (var response in new[]
        {
            await client.PostTakeBackAsync(other, movement, 0, "دلیل"),
            await client.PostTakeBackAsync(material, missing, 1, "دلیل"),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("inventory.movement_not_found", await response.ErrorCode());
        }
    }

    [Theory]
    [InlineData(Role.Owner)]
    [InlineData(Role.Manager)]
    [InlineData(Role.Operator)]
    public async Task Every_staff_role_buys_counts_and_takes_back(Role role)
    {
        using var client = await factory.CreateClientAsAsync(role);
        var material = (await client.CreateMaterialAsync(unit: "metre")).Id();

        await client.PurchaseAsync(material, 50, Today);
        var count = (await client.CountAsync(material, 40)).LastMovement();

        Assert.Null((await client.TakeBackAsync(material, count)).OnHand());
    }

    [Fact]
    public async Task An_anonymous_caller_neither_reads_nor_writes_the_stock()
    {
        using var client = factory.CreateBrowserClient();
        var any = Guid.CreateVersion7();

        foreach (var response in new[]
        {
            await client.GetAsync($"{Materials}/{any}/stock", Cancel),
            await client.GetAsync("/panel/inventory/low", Cancel),
            await client.PostPurchaseAsync(any, 0, 5, Today),
            await client.PostCountAsync(any, 0, 5),
            await client.PostTakeBackAsync(any, any, 0, "دلیل"),
        })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Each_row_is_audited_with_who_wrote_it()
    {
        using var client = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var material = (await client.CreateMaterialAsync(unit: "metre")).Id();
        var movement = (await client.CountAsync(material, 80)).LastMovement();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await db.AuditEntries.AsNoTracking()
            .SingleAsync(e => e.EntityType == "stock_movements" && e.EntityId == movement.ToString(), Cancel);

        Assert.Equal(session.User.Id, entry.UserId);
        Assert.Equal(AuditAction.Created, entry.Action);
        using var changes = JsonDocument.Parse(entry.Changes);
        Assert.Equal(80, changes.RootElement.GetProperty("amount").GetProperty("new").GetDecimal());
        Assert.Equal("metre", changes.RootElement.GetProperty("unit").GetProperty("new").GetString());
    }

    [Theory]
    [InlineData("update stock_movements set amount = 1")]
    [InlineData("update stock_movements set occurred_on = occurred_on - 1")]
    [InlineData("delete from stock_movements")]
    [InlineData("truncate stock_movements")]
    public async Task The_database_refuses_to_change_or_delete_a_row(string sql)
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        await client.CountAsync(material, 80);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));

        Assert.StartsWith("stock_movements are never changed", exception.MessageText, StringComparison.Ordinal);
        Assert.Equal(80, (await client.GetStockAsync(material)).OnHand());
    }

    [Fact]
    public async Task The_database_refuses_a_row_out_of_turn_in_another_unit_or_that_breaks_a_rule()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        var count = (await client.CountAsync(material, 80)).LastMovement();
        var other = (await client.CreateMaterialAsync(unit: "metre")).Id();
        var otherCount = (await client.CountAsync(other, 80)).LastMovement();

        Task Insert(string kind = "Count", decimal amount = 80, string unit = "metre", int number = 2, Guid? reverses = null, string? reason = null, int day = 0, int minutes = 0, bool? onShelf = null) =>
            InsertAsync(material, kind, amount, unit, number, Today.AddDays(day), reverses, reason, minutes, onShelf);

        foreach (var (refused, message) in new (Func<Task>, string)[]
        {
            (() => Insert(number: 3), "stock_movements: a row takes the next number"),
            (() => Insert(number: 1), "stock_movements: a row takes the next number"),
            (() => Insert(unit: "roll"), "stock_movements: a row is in its material's unit"),
            (() => Insert(reverses: otherCount, reason: "دلیل"), "stock_movements: a row that takes another back"),
            (() => Insert(amount: 79, reverses: count, reason: "دلیل"), "stock_movements: a row that takes another back"),
            (() => Insert(kind: "Purchase", reverses: count, reason: "دلیل"), "stock_movements: a row that takes another back"),
            (() => Insert(day: -1, reverses: count, reason: "دلیل"), "stock_movements: a row that takes another back"),
            (() => Insert(minutes: -1, reverses: count, reason: "دلیل"), "stock_movements: a row that takes another back"),
            (() => Insert(onShelf: true, reverses: count, reason: "دلیل"), "stock_movements: a row that takes another back"),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(refused);
            Assert.StartsWith(message, exception.MessageText, StringComparison.Ordinal);
        }

        foreach (var (refused, constraint) in new (Func<Task>, string)[]
        {
            (() => Insert(amount: -1), "ck_stock_movements_amount"),
            (() => Insert(kind: "Purchase", amount: 0), "ck_stock_movements_amount"),
            (() => Insert(amount: 1_000_001), "ck_stock_movements_amount"),
            (() => Insert(kind: "Used"), "ck_stock_movements_kind"),
            (() => Insert(onShelf: true), "ck_stock_movements_on_shelf"),
            (() => Insert(reason: "دلیل"), "ck_stock_movements_reason"),
            (() => Insert(reverses: count), "ck_stock_movements_reason"),
            (() => Insert(reverses: count, reason: " \t "), "ck_stock_movements_reason_not_blank"),
        })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(refused);
            Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
            Assert.Equal(constraint, exception.ConstraintName);
        }

        // The right one passes, and only once; the row that did it is not taken back either.
        await Insert(reverses: count, reason: "دلیل");
        var twice = await Assert.ThrowsAsync<PostgresException>(() => Insert(number: 3, reverses: count, reason: "دلیل"));
        Assert.Equal("ix_stock_movements_reverses_id", twice.ConstraintName);
        var reversal = (await client.GetStockAsync(material)).LastMovement();
        var back = await Assert.ThrowsAsync<PostgresException>(() => Insert(number: 3, reverses: reversal, reason: "دلیل"));
        Assert.StartsWith("stock_movements: a row that takes another back", back.MessageText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_database_keeps_a_unit_and_a_row_saved_at_the_same_moment_from_crossing()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;

        // A purchase in metres is being saved: the change of the unit waits for it, then is refused, with its code.
        await using (var saving = new NpgsqlConnection(factory.ConnectionString))
        {
            await saving.OpenAsync(Cancel);
            await using var transaction = await saving.BeginTransactionAsync(Cancel);
            await InsertOnAsync(saving, material, "Purchase", 50, "metre", 1, Today);

            var change = PutUnitAsync(client, material, "roll");
            await WaitUntilSomeoneWaitsForAsync(saving.ProcessID);
            await transaction.CommitAsync(Cancel);

            var refused = await change;
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("inventory.unit_in_use", await refused.ErrorCode());
        }

        // The other way round: the unit is being changed, and the count in metres waits, then is told the stock changed.
        var other = (await client.CreateMaterialAsync(unit: "metre")).Id();
        await using (var changing = new NpgsqlConnection(factory.ConnectionString))
        {
            await changing.OpenAsync(Cancel);
            await using var transaction = await changing.BeginTransactionAsync(Cancel);
            await using var command = new NpgsqlCommand("update materials set unit = 'roll' where id = @id", changing);
            command.Parameters.AddWithValue("id", other);
            await command.ExecuteNonQueryAsync(Cancel);

            var count = client.PostCountAsync(other, 0, 50);
            await WaitUntilSomeoneWaitsForAsync(changing.ProcessID);
            await transaction.CommitAsync(Cancel);

            var refused = await count;
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("inventory.stock_changed", await refused.ErrorCode());
            Assert.Empty((await client.GetStockAsync(other)).Movements());
        }
    }

    [Fact]
    public async Task The_database_keeps_two_rows_saved_at_the_same_moment_from_taking_one_number()
    {
        var (client, material) = await MetresAsync();
        using var _ = client;
        await using var saving = new NpgsqlConnection(factory.ConnectionString);
        await saving.OpenAsync(Cancel);
        await using var transaction = await saving.BeginTransactionAsync(Cancel);
        await InsertOnAsync(saving, material, "Count", 80, "metre", 1, Today);

        // Its page saw no row, as the other's did: it waits on the number, then is told the stock changed.
        var second = client.PostCountAsync(material, 0, 90);
        await WaitUntilSomeoneWaitsForAsync(saving.ProcessID);
        await transaction.CommitAsync(Cancel);

        var refused = await second;
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("inventory.stock_changed", await refused.ErrorCode());
        Assert.Equal(80, (await client.GetStockAsync(material)).OnHand());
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
        await migrator.MigrateAsync("20261225214639_Materials", Cancel);
        await migrator.MigrateAsync(cancellationToken: Cancel);

        var material = Material.Create("آستر", "metre", null).Value;
        db.Materials.Add(material);
        db.StockMovements.Add(StockMovement.Count(material.Id, material.Unit, 80, 1, Today, factory.Time.GetUtcNow()).Value);
        await db.SaveChangesAsync(Cancel);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync("20261225214639_Materials", Cancel));
        Assert.StartsWith("StockMovements cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
        Assert.Equal(1, await db.StockMovements.CountAsync(Cancel));

        // Nor is the answer dropped from under a purchase, which would put it on the stock a second time.
        await migrator.MigrateAsync(cancellationToken: Cancel);
        db.StockMovements.Add(
            StockMovement.Purchase(material.Id, material.Unit, 50, Today, 2, Today, factory.Time.GetUtcNow(), onShelfAtCount: true).Value);
        await db.SaveChangesAsync(Cancel);

        refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync("20261225225125_StockMovements", Cancel));
        Assert.StartsWith("StockPurchaseOnShelf cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
    }

    /// <summary>A client of the operator's and a material counted in metres, with no row yet.</summary>
    private async Task<(HttpClient Client, Guid Material)> MetresAsync()
    {
        var client = await factory.CreateClientAsAsync(Role.Operator);
        return (client, (await client.CreateMaterialAsync(unit: "metre")).Id());
    }

    private static async Task<HttpResponseMessage> PutUnitAsync(HttpClient client, Guid material, string unit, decimal? lowLevel = null)
    {
        var name = (await (await client.GetAsync($"{Materials}/{material}", Cancel)).Body()).GetProperty("name").GetString();
        return await client.PutAsJsonAsync($"{Materials}/{material}", new { name, unit, lowLevel }, Cancel);
    }

    private static DateOnly Day(JsonElement element, string property) =>
        DateOnly.Parse(element.GetProperty(property).GetString()!, System.Globalization.CultureInfo.InvariantCulture);

    private static decimal? Number(JsonElement element, string property) =>
        element.GetProperty(property) is { ValueKind: not JsonValueKind.Null } value ? value.GetDecimal() : null;

    /// <summary>Waits until another connection waits for the lock of <paramref name="holder"/>, so the order of the two is the test's.</summary>
    private async Task WaitUntilSomeoneWaitsForAsync(int holder)
    {
        await using var watcher = new NpgsqlConnection(factory.ConnectionString);
        await watcher.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(
            "select exists (select 1 from pg_stat_activity where @holder = any (pg_blocking_pids(pid)))", watcher);
        command.Parameters.AddWithValue("holder", holder);

        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (await command.ExecuteScalarAsync(Cancel) is true)
            {
                return;
            }

            await Task.Delay(25, Cancel);
        }

        Assert.Fail("The second save never waited on the first.");
    }

    private async Task InsertAsync(
        Guid material, string kind, decimal amount, string unit, int number, DateOnly day, Guid? reverses, string? reason, int minutes, bool? onShelf)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await InsertOnAsync(connection, material, kind, amount, unit, number, day, reverses, reason, minutes, onShelf);
    }

    private async Task InsertOnAsync(
        NpgsqlConnection connection,
        Guid material,
        string kind,
        decimal amount,
        string unit,
        int number,
        DateOnly day,
        Guid? reverses = null,
        string? reason = null,
        int minutes = 0,
        bool? onShelf = null)
    {
        await using var command = new NpgsqlCommand(
            "insert into stock_movements (id, material_id, kind, amount, unit, occurred_on, number, recorded_at, reverses_id, reason, on_shelf_at_count) "
            + "values (gen_random_uuid(), @material, @kind, @amount, @unit, @day, @number, @recorded, @reverses, @reason, @onShelf)",
            connection);
        command.Parameters.AddWithValue("material", material);
        command.Parameters.AddWithValue("kind", kind);
        command.Parameters.AddWithValue("amount", amount);
        command.Parameters.AddWithValue("unit", unit);
        command.Parameters.AddWithValue("day", day);
        command.Parameters.AddWithValue("number", number);
        command.Parameters.AddWithValue("recorded", factory.Time.GetUtcNow().AddMinutes(minutes));
        command.Parameters.AddWithValue("reverses", (object?)reverses ?? DBNull.Value);
        command.Parameters.AddWithValue("reason", (object?)reason ?? DBNull.Value);
        command.Parameters.AddWithValue("onShelf", (object?)onShelf ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
