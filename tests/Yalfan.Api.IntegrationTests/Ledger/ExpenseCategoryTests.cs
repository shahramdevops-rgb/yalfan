using System.Globalization;
using System.Net;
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
using static Yalfan.Api.IntegrationTests.Ledger.ExpenseCategoryApi;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>
/// What money that went out of the workshop's accounts was for (task 7.3, ADR 0096). The tests of a class share one
/// database, so each adds categories of its own and leaves the ones of the list as they are.
/// </summary>
public sealed class ExpenseCategoryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string ReminderRefused =
        "new row for relation \"expense_categories\" violates check constraint \"ck_expense_categories_reminder\"";

    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task The_list_begins_with_the_workshops_own_and_the_two_that_are_counted_apart()
    {
        using var client = await factory.CreateClientAsAsync(Role.Owner);

        var list = (await client.GetExpenseCategoriesAsync()).Take(9).ToList();

        Assert.Equal(
            ["اجاره", "قبض‌ها", "خرید پارچه و وسایل", "دستمزد کارگران", "تعمیر چرخ", "کرایه و حمل", "کارمزد بانک", "متفرقه", "برداشت شخصی"],
            list.Select(Name));
        Assert.All(list[..7], category => Assert.Equal("expense", Kind(category)));
        Assert.Equal((Other, "other", Personal, "personal"), (list[7].Id(), Kind(list[7]), list[8].Id(), Kind(list[8])));
        Assert.All(list, category => Assert.True(category.GetProperty("isActive").GetBoolean()));
        // Nobody but the workshop knows on which day its rent is paid.
        Assert.All(list, category => Assert.Equal((null, null), Reminder(category)));

        // As the application would have written them: a name it would tidy could be added a second time.
        Assert.All(list, category => Assert.Equal(ExpenseCategory.NormalizeName(Name(category)), Name(category)));
    }

    [Fact]
    public async Task Money_that_went_out_says_what_it_was_for_and_more_only_when_there_is_more()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();

        await (await client.PostMoneyAsync(bank, 1, "out", 40_000_000, Today, reason: null, Rent)).OkAsync();
        await (await client.PostMoneyAsync(bank, 2, "out", 2_000_000, Today, " آبدارخانه ", Other)).OkAsync();
        await (await client.PostMoneyAsync(bank, 3, "in", 5_000_000, Today, "فروش یک کیف")).OkAsync();
        var after = await (await client.PostMoneyAsync(bank, 4, "out", 10_000_000, Today, " ", Personal)).OkAsync();

        Assert.Equal(53_000_000, after.GetProperty("balance").GetInt64());
        var rows = (await client.GetRowsAsync(bank)).Reverse().ToList();
        Assert.Equal([null, "اجاره", "متفرقه", null, "برداشت شخصی"], rows.Select(CategoryName));
        Assert.Equal([null, null, "آبدارخانه", "فروش یک کیف", null], rows.Select(row => row.GetProperty("reason").GetString()));
    }

    [Fact]
    public async Task A_row_taken_back_leaves_nothing_spent_on_its_category()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100_000_000)).Id();
        var category = (await AddAsync(client)).Id();
        await (await client.PostMoneyAsync(bank, 1, "out", 7_000_000, Today, reason: null, category)).OkAsync();
        await (await client.PostMoneyAsync(bank, 2, "out", 3_000_000, Today, reason: null, category)).OkAsync();

        await (await client.PostRowBackAsync(bank, await client.LastRowAsync(bank), 3)).OkAsync();

        var ofIt = (await client.GetRowsAsync(bank)).Where(row => CategoryName(row) is not null).ToList();
        Assert.Equal((3, -7_000_000), (ofIt.Count, ofIt.Sum(row => row.GetProperty("amount").GetInt64())));
        Assert.All(ofIt, row => Assert.Equal(category, row.GetProperty("expenseCategory").Id()));
    }

    [Fact]
    public async Task What_was_left_out_or_does_not_belong_is_said_beside_its_field()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100)).Id();
        var tooLong = new string('ا', MoneyMovement.ReasonMaxLength + 1);

        foreach (var (response, field, code) in new (Task<HttpResponseMessage>, string, string)[]
        {
            (client.PostMoneyAsync(bank, 1, "out", 5, Today, "اجاره", expenseCategoryId: null), "expenseCategoryId", "validation.required"),
            (client.PostMoneyAsync(bank, 1, "in", 5, Today, "فروش", Rent), "expenseCategoryId", "validation.invalid"),
            (client.PostMoneyAsync(bank, 1, "out", 5, Today, tooLong, Rent), "reason", "validation.too_long"),
            (client.PostExpenseCategoryAsync(" "), "name", "validation.required"),
            (client.PostExpenseCategoryAsync(new string('ا', ExpenseCategory.NameMaxLength + 1)), "name", "validation.too_long"),
            (client.RenameExpenseCategoryAsync(Rent, null), "name", "validation.required"),
        })
        {
            Assert.Equal((field, code), (field, await (await response).FieldCodeAsync(field)));
        }

        // «متفرقه» says nothing by itself.
        await RefusedAsync(await client.PostMoneyAsync(bank, 1, "out", 5, Today, " ", Other), HttpStatusCode.BadRequest, "ledger.reason_required");
        await RefusedAsync(
            await client.PostMoneyAsync(bank, 1, "out", 5, Today, "اجاره", Guid.CreateVersion7()), HttpStatusCode.NotFound, "expense_category.not_found");

        Assert.Equal(1, (await client.GetMoneyAccountAsync(bank)).RowCount());
    }

    [Fact]
    public async Task A_category_is_added_renamed_and_switched_off_and_its_rows_keep_it()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var bank = (await client.CreateMoneyAccountAsync(100)).Id();
        var added = await AddAsync(client);
        Assert.Equal(("expense", true), (Kind(added), added.GetProperty("isActive").GetBoolean()));
        await (await client.PostMoneyAsync(bank, 1, "out", 5, Today, reason: null, added.Id())).OkAsync();

        var name = ExpenseCategory.NormalizeName(CatalogApi.UniqueName("بیمه"));
        Assert.Equal(name, Name(await (await client.RenameExpenseCategoryAsync(added.Id(), name)).OkAsync()));
        Assert.False((await (await client.SwitchExpenseCategoryAsync(added.Id(), on: false)).OkAsync()).GetProperty("isActive").GetBoolean());

        // The same category under its new name; and money typed on a page opened before it was switched off went for it all
        // the same.
        await (await client.PostMoneyAsync(bank, 2, "out", 5, Today, reason: null, added.Id())).OkAsync();
        Assert.Equal([name, name, null], (await client.GetRowsAsync(bank)).Select(CategoryName));
        Assert.False((await client.GetExpenseCategoriesAsync()).Single(each => each.Id() == added.Id()).GetProperty("isActive").GetBoolean());

        Assert.True((await (await client.SwitchExpenseCategoryAsync(added.Id(), on: true)).OkAsync()).GetProperty("isActive").GetBoolean());
        foreach (var response in new[]
        {
            await client.RenameExpenseCategoryAsync(Guid.CreateVersion7(), name),
            await client.SwitchExpenseCategoryAsync(Guid.CreateVersion7(), on: false),
        })
        {
            await RefusedAsync(response, HttpStatusCode.NotFound, "expense_category.not_found");
        }
    }

    [Fact]
    public async Task An_expense_of_every_month_says_from_which_day_and_since_when()
    {
        var written = Today;
        Guid category;
        using (var manager = await factory.CreateClientAsAsync(Role.Manager))
        {
            var added = await AddAsync(manager);
            category = added.Id();
            Assert.Equal((null, null), Reminder(added));

            Assert.Equal((28, written), Reminder(await (await manager.RemindOfExpenseAsync(category, 28)).OkAsync()));

            // A name put right leaves it.
            var renamed = await manager.RenameExpenseCategoryAsync(category, CatalogApi.UniqueName("بیمه"));
            Assert.Equal((28, written), Reminder(await renamed.OkAsync()));
        }

        // Later, since a login does not last that long, and by the owner.
        factory.Time.Advance(TimeSpan.FromDays(40));
        using var owner = await factory.CreateClientAsAsync(Role.Owner);
        Assert.Equal((5, written), Reminder(await (await owner.RemindOfExpenseAsync(category, 5)).OkAsync()));

        // Switched off and on again, it is asked from then on, and the day stays written.
        await (await owner.SwitchExpenseCategoryAsync(category, on: false)).OkAsync();
        Assert.Equal((5, Today), Reminder(await (await owner.SwitchExpenseCategoryAsync(category, on: true)).OkAsync()));
        Assert.Equal((5, Today), Reminder((await owner.GetExpenseCategoriesAsync()).Single(each => each.Id() == category)));

        Assert.Equal((null, null), Reminder(await (await owner.RemindOfExpenseAsync(category, null)).OkAsync()));
        Assert.Equal((null, null), Reminder((await owner.GetExpenseCategoriesAsync()).Single(each => each.Id() == category)));
    }

    [Fact]
    public async Task A_reminder_is_refused_a_day_no_month_has_and_a_category_that_is_no_monthly_expense()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var category = (await AddAsync(client)).Id();
        await (await client.RemindOfExpenseAsync(category, 5)).OkAsync();

        foreach (var day in new[] { 0, 32 })
        {
            await RefusedAsync(
                await client.RemindOfExpenseAsync(category, day), HttpStatusCode.BadRequest, "expense_category.reminder_day_out_of_range");
        }

        foreach (var kind in new[] { Other, Personal })
        {
            await RefusedAsync(
                await client.RemindOfExpenseAsync(kind, 5), HttpStatusCode.UnprocessableEntity, "expense_category.not_reminded");
        }

        await RefusedAsync(
            await client.RemindOfExpenseAsync(Guid.CreateVersion7(), 5), HttpStatusCode.NotFound, "expense_category.not_found");

        var list = await client.GetExpenseCategoriesAsync();
        Assert.Equal((5, Today), Reminder(list.Single(each => each.Id() == category)));
        Assert.All(list.Where(each => Kind(each) != "expense"), each => Assert.Equal((null, null), Reminder(each)));
    }

    [Fact]
    public async Task Two_categories_do_not_have_one_name_however_it_is_typed()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var name = CatalogApi.UniqueName("کرایه") + " 2";
        await (await client.PostExpenseCategoryAsync(name)).OkAsync();
        var other = (await AddAsync(client)).Id();
        var typedAgain = $" {name.Replace('ک', 'ك').Replace('2', '۲')}";

        await RefusedAsync(await client.PostExpenseCategoryAsync(typedAgain), HttpStatusCode.Conflict, "expense_category.name_taken");
        await RefusedAsync(await client.RenameExpenseCategoryAsync(other, typedAgain), HttpStatusCode.Conflict, "expense_category.name_taken");
    }

    [Fact]
    public async Task Only_the_owner_and_the_manager_reach_the_list()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        using var nobody = factory.CreateBrowserClient();

        foreach (var (client, status) in new[] { (office, HttpStatusCode.Forbidden), (nobody, HttpStatusCode.Unauthorized) })
        {
            foreach (var response in new[]
            {
                await client.GetAsync(ExpenseCategories, Cancel),
                await client.PostExpenseCategoryAsync("بیمه"),
                await client.RenameExpenseCategoryAsync(Rent, "بیمه"),
                await client.SwitchExpenseCategoryAsync(Rent, on: false),
                await client.SwitchExpenseCategoryAsync(Rent, on: true),
                await client.RemindOfExpenseAsync(Rent, 5),
            })
            {
                Assert.Equal(status, response.StatusCode);
            }
        }
    }

    [Fact]
    public async Task Each_change_of_the_list_is_audited_with_who_made_it()
    {
        using var client = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Manager));
        var added = await AddAsync(client);
        var category = added.Id();
        var name = Name(await (await client.RenameExpenseCategoryAsync(category, CatalogApi.UniqueName("نام تازه"))).OkAsync());
        await (await client.RemindOfExpenseAsync(category, 5)).OkAsync();
        await (await client.SwitchExpenseCategoryAsync(category, on: false)).OkAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var entries = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.AsNoTracking()
            .Where(entry => entry.EntityType == "expense_categories" && entry.EntityId == category.ToString())
            .OrderBy(entry => entry.Id)
            .ToListAsync(Cancel);
        Assert.Equal([AuditAction.Created, AuditAction.Updated, AuditAction.Updated, AuditAction.Updated], entries.Select(entry => entry.Action));
        // A new name changes how past rows read, so what it was before is kept with it.
        var renamed = JsonDocument.Parse(entries[1].Changes).RootElement.GetProperty("name");
        Assert.Equal((Name(added), name), (renamed.GetProperty("old").GetString(), renamed.GetProperty("new").GetString()));
        Assert.Equal(5, JsonDocument.Parse(entries[2].Changes).RootElement.GetProperty("reminderDay").GetProperty("new").GetInt32());
        Assert.All(entries, entry => Assert.Equal(session.User.Id, entry.UserId));
    }

    [Theory]
    [InlineData("update expense_categories set kind = 'Expense' where kind = 'Personal'", "expense_categories: a category's kind never changes")]
    [InlineData("insert into expense_categories values (gen_random_uuid(), 'دیگر', 'Other', true)", "duplicate key")]
    [InlineData("insert into expense_categories values (gen_random_uuid(), 'متفرقه', 'Expense', true)", "duplicate key")]
    [InlineData("insert into expense_categories values (gen_random_uuid(), 'دیگر', 'Gift', true)", "new row for relation \"expense_categories\" violates")]
    [InlineData("update expense_categories set reminder_day = 32, reminded_since = '2026-12-29' where kind = 'Expense'", ReminderRefused)]
    [InlineData("update expense_categories set reminder_day = 0, reminded_since = '2026-12-29' where kind = 'Expense'", ReminderRefused)]
    [InlineData("update expense_categories set reminder_day = 5, reminded_since = '2026-12-29' where kind = 'Other'", ReminderRefused)]
    [InlineData("update expense_categories set reminder_day = 5, reminded_since = null where kind = 'Expense'", ReminderRefused)]
    [InlineData("update expense_categories set reminder_day = null, reminded_since = '2026-12-29' where kind = 'Expense'", ReminderRefused)]
    public async Task The_database_keeps_how_a_category_is_counted_and_reminded_of(string sql, string message)
    {
        // The list is there once the factory's API has started.
        using var client = await factory.CreateClientAsAsync(Role.Owner);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(factory.ConnectionString, sql));

        Assert.StartsWith(message, exception.MessageText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_was_typed_before_the_categories_keeps_its_words_and_is_still_taken_back()
    {
        const string Before = "20261229054022_StoreNotes";
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).UseSnakeCaseNamingConvention().Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Before, Cancel);
        var account = MoneyAccount.Create("ملت", MoneyAccountKind.Bank, Today).Value;
        db.MoneyAccounts.Add(account);
        await db.SaveChangesAsync(Cancel);
        await ExecuteAsync(
            connectionString,
            "insert into money_movements (id, account_id, kind, amount, currency, occurred_on, number, recorded_at, reason) "
            + "select gen_random_uuid(), id, 'Out', -5, 'IRR', opened_on, 1, now(), 'اجارهٔ آذر' from money_accounts");

        await migrator.MigrateAsync(cancellationToken: Cancel);

        var old = await db.MoneyMovements.AsNoTracking().SingleAsync(Cancel);
        Assert.Equal((null, "اجارهٔ آذر"), (old.ExpenseCategoryId, old.Reason));
        db.MoneyMovements.Add(old.TakeBack("دو بار نوشتم", 2, old.RecordedAt.AddMinutes(1)).Value);
        await db.SaveChangesAsync(Cancel);

        // With no row that names a category it goes back and comes again; with one it does not.
        await migrator.MigrateAsync(Before, Cancel);
        await migrator.MigrateAsync(cancellationToken: Cancel);
        var rent = await db.ExpenseCategories.SingleAsync(category => category.Id == Rent, Cancel);
        db.MoneyMovements.Add(
            MoneyMovement.ForOut(account, rent, Money.Rial(5), Today, null, 3, Today, old.RecordedAt.AddMinutes(2)).Value);
        await db.SaveChangesAsync(Cancel);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(Before, Cancel));
        Assert.StartsWith("ExpenseCategories cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
        Assert.Equal(3, await db.MoneyMovements.CountAsync(Cancel));
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private static async Task<JsonElement> AddAsync(HttpClient client) =>
        await (await client.PostExpenseCategoryAsync(CatalogApi.UniqueName("خرج"))).OkAsync();

    private static string? Name(JsonElement category) => category.GetProperty("name").GetString();

    private static string? Kind(JsonElement category) => category.GetProperty("kind").GetString();

    private static (int? Day, DateOnly? Since) Reminder(JsonElement category) => (
        category.GetProperty("reminderDay") is { ValueKind: JsonValueKind.Number } day ? day.GetInt32() : null,
        category.GetProperty("remindedSince") is { ValueKind: JsonValueKind.String } since ? DateOnly.Parse(since.GetString()!, CultureInfo.InvariantCulture) : null);

    private static string? CategoryName(JsonElement row) =>
        row.GetProperty("expenseCategory") is { ValueKind: not JsonValueKind.Null } category ? Name(category) : null;

    private static async Task RefusedAsync(HttpResponseMessage response, HttpStatusCode status, string code) =>
        Assert.Equal((status, code), (response.StatusCode, await response.ErrorCode()));
}
