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
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>
/// The rate card (ADR 0021): append-only piece rates per outside part of a model (ADR 0033), with
/// start dates. Each test makes its own model, because the tests of a class share one database.
/// </summary>
public sealed class PieceRateTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Rates = "/panel/production/rates";

    [Fact]
    public async Task The_rate_in_force_on_any_day_comes_from_the_start_dates()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, part) = await ModelAndPartAsync(client);
        await client.AddRateAsync(product, part, 1_000_000, "2026-01-01");
        await client.AddRateAsync(product, part, 1_200_000, "2026-12-01");

        Assert.Null((await RateOn(client, product, part, "2025-12-31")).Amount);
        Assert.Equal((1_000_000, "2026-01-01"), await RateOn(client, product, part, "2026-01-01"));
        Assert.Equal((1_000_000, "2026-01-01"), await RateOn(client, product, part, "2026-11-30"));
        Assert.Equal((1_200_000, "2026-12-01"), await RateOn(client, product, part, "2026-12-01"));
    }

    [Fact]
    public async Task The_rate_card_lists_every_outside_part_in_the_order_of_the_page_with_or_without_a_rate()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, body) = await ModelAndPartAsync(client);
        var handle = await client.AddOutsidePartAsync(product, "دسته");
        var pocket = await client.AddOutsidePartAsync(product, "جیب عقب");
        await client.AddRateAsync(product, body, 450_000, "2026-01-01");
        await client.AddRateAsync(product, pocket, 90_000, "2026-01-01");
        await client.DeactivateAsync($"/panel/production/products/{product}/parts/{pocket}");

        var card = await (await client.GetAsync($"{Rates}?productId={product}&on=2026-06-01", Cancel)).Body();

        Assert.Equal(product, card.GetProperty("productId").GetGuid());
        Assert.True(card.GetProperty("productNumber").GetInt32() >= 101);
        Assert.Equal("2026-06-01", card.GetProperty("on").GetString());

        // Only the outside parts: ironing, the hardware and packing are done inside, with no rate.
        var parts = card.GetProperty("parts").EnumerateArray().ToList();
        Assert.Equal([body, handle, pocket], parts.Select(PartId));
        Assert.Equal(["تنه", "دسته", "جیب عقب"], parts.Select(p => p.GetProperty("part").GetProperty("name").GetString()));
        Assert.Equal([450_000L, null, 90_000L], parts.Select(Amount));

        // A switched-off part keeps its rate, shown greyed on the page; a work order leaves it out.
        Assert.Equal([true, true, false], parts.Select(p => p.GetProperty("part").GetProperty("isActive").GetBoolean()));
        Assert.Equal("دوخت", parts[0].GetProperty("part").GetProperty("stage").GetProperty("name").GetString());
    }

    [Fact]
    public async Task Without_a_day_the_rate_card_is_for_the_workshops_today()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, part) = await ModelAndPartAsync(client);
        var today = factory.Services.GetRequiredService<IClock>().Today;
        await client.AddRateAsync(product, part, 300_000, Iso(today));
        await client.AddRateAsync(product, part, 350_000, Iso(today.AddDays(1)));

        var card = await (await client.GetAsync($"{Rates}?productId={product}", Cancel)).Body();

        Assert.Equal(Iso(today), card.GetProperty("on").GetString());
        var rated = Assert.Single(card.GetProperty("parts").EnumerateArray(), p => PartId(p) == part);
        Assert.Equal(300_000, rated.GetProperty("amount").GetInt64());
    }

    [Fact]
    public async Task A_correction_with_the_same_start_date_wins_and_the_history_keeps_both()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, part) = await ModelAndPartAsync(client);
        var mistyped = await client.AddRateAsync(product, part, 120_000, "2026-11-01");
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var corrected = await client.AddRateAsync(product, part, 1_200_000, "2026-11-01");

        Assert.Equal((1_200_000, "2026-11-01"), await RateOn(client, product, part, "2026-11-23"));

        var history = await History(client, $"productId={product}");
        Assert.Equal([corrected, mistyped], history.Select(entry => entry.GetProperty("id").GetGuid()));
        Assert.False(history[0].GetProperty("isReplaced").GetBoolean());
        Assert.True(history[1].GetProperty("isReplaced").GetBoolean());
        Assert.Equal(120_000, history[1].GetProperty("amount").GetInt64());
    }

    [Fact]
    public async Task Two_parts_of_the_same_kind_of_work_have_their_own_rates()
    {
        // The body and the handle are both sewing; the same start date corrects only its own part.
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, body) = await ModelAndPartAsync(client);
        var handle = await client.AddOutsidePartAsync(product, "دسته");
        await client.AddRateAsync(product, body, 800_000, "2026-01-01");
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await client.AddRateAsync(product, handle, 150_000, "2026-01-01");

        Assert.Equal((800_000, "2026-01-01"), await RateOn(client, product, body, "2026-06-01"));
        Assert.Equal((150_000, "2026-01-01"), await RateOn(client, product, handle, "2026-06-01"));
        Assert.All(await History(client, $"productId={product}"), entry => Assert.False(entry.GetProperty("isReplaced").GetBoolean()));
    }

    [Fact]
    public async Task The_history_keeps_every_rate_grouped_by_part_newest_first()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, body) = await ModelAndPartAsync(client);
        var handle = await client.AddOutsidePartAsync(product, "دسته");
        var oldBody = await client.AddRateAsync(product, body, 900_000, "2025-03-21");
        var handleRate = await client.AddRateAsync(product, handle, 150_000, "2025-03-21");
        var newBody = await client.AddRateAsync(product, body, 1_100_000, "2026-03-21");
        var futureBody = await client.AddRateAsync(product, body, 1_300_000, "2027-03-21");

        var all = await History(client, $"productId={product}");
        var bodyOnly = await History(client, $"productId={product}&partId={body}");

        Assert.Equal([futureBody, newBody, oldBody, handleRate], all.Select(entry => entry.GetProperty("id").GetGuid()));
        Assert.All(all, entry => Assert.False(entry.GetProperty("isReplaced").GetBoolean()));
        Assert.Equal([futureBody, newBody, oldBody], bodyOnly.Select(entry => entry.GetProperty("id").GetGuid()));

        var first = bodyOnly[0];
        Assert.Equal(body, first.GetProperty("partId").GetGuid());
        Assert.Equal(1_300_000, first.GetProperty("amount").GetInt64());
        Assert.Equal("2027-03-21", first.GetProperty("startsOn").GetString());
        Assert.Equal(factory.Time.GetUtcNow(), first.GetProperty("enteredAt").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task A_part_done_inside_the_workshop_takes_no_rate()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, _) = await ModelAndPartAsync(client);
        var ironing = (await client.PartsOfAsync(product)).Single(p => p.GetProperty("name").GetString() == "اتوکاری").GetProperty("id").GetGuid();

        var response = await client.PostAsJsonAsync(Rates, new { productId = product, partId = ironing, amount = 50_000, startsOn = "2026-01-01" }, Cancel);
        var history = await client.GetAsync($"{Rates}/history?productId={product}&partId={ironing}", Cancel);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("production.part_inside", await response.ErrorCode());
        Assert.Equal("production.part_not_found", await history.ErrorCode());
    }

    [Fact]
    public async Task A_switched_off_part_takes_no_new_rate_and_keeps_its_history()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, part) = await ModelAndPartAsync(client);
        await client.AddRateAsync(product, part, 500_000, "2026-01-01");
        await client.DeactivateAsync($"/panel/production/products/{product}/parts/{part}");

        var newRate = await client.PostAsJsonAsync(Rates, new { productId = product, partId = part, amount = 600_000, startsOn = "2026-12-01" }, Cancel);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, newRate.StatusCode);
        Assert.Equal("production.part_inactive", await newRate.ErrorCode());
        var entry = Assert.Single(await History(client, $"productId={product}&partId={part}"));
        Assert.Equal(500_000, entry.GetProperty("amount").GetInt64());
        Assert.Equal((500_000, "2026-01-01"), await RateOn(client, product, part, "2026-12-31"));
    }

    [Fact]
    public async Task A_part_is_reached_only_through_its_own_model()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, _) = await ModelAndPartAsync(client);
        var (_, othersPart) = await ModelAndPartAsync(client);

        var response = await client.PostAsJsonAsync(Rates, new { productId = product, partId = othersPart, amount = 10_000, startsOn = "2026-01-01" }, Cancel);
        var history = await client.GetAsync($"{Rates}/history?productId={product}&partId={othersPart}", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("production.part_not_found", await response.ErrorCode());
        Assert.Equal("production.part_not_found", await history.ErrorCode());
        Assert.Empty(await History(client, $"productId={product}"));
    }

    [Theory]
    [InlineData("update piece_rates set amount = 1")]
    [InlineData("delete from piece_rates")]
    [InlineData("truncate piece_rates")]
    public async Task The_database_refuses_to_change_or_delete_a_rate(string sql)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, part) = await ModelAndPartAsync(client);
        await client.AddRateAsync(product, part, 500_000, "2026-01-01");

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
        Assert.Contains("piece_rates is append-only", exception.MessageText, StringComparison.Ordinal);
        Assert.Equal((500_000, "2026-01-01"), await RateOn(client, product, part, "2026-06-01"));
    }

    [Fact]
    public async Task Adding_a_rate_is_audited_with_the_amount_in_rial()
    {
        using var client = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var (product, part) = await ModelAndPartAsync(client);

        var id = await client.AddRateAsync(product, part, 1_250_000, "2026-02-01");

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entityId = id.ToString();
        var entry = Assert.Single(await db.AuditEntries.AsNoTracking()
            .Where(e => e.EntityType == "piece_rates" && e.EntityId == entityId)
            .ToListAsync(Cancel));

        Assert.Equal(AuditAction.Created, entry.Action);
        Assert.Equal(session.User.Id, entry.UserId);
        using var document = JsonDocument.Parse(entry.Changes);
        var changes = document.RootElement;
        Assert.Equal(1_250_000, changes.GetProperty("amount").GetProperty("new").GetInt64());
        Assert.Equal("IRR", changes.GetProperty("currency").GetProperty("new").GetString());
        Assert.Equal(part, changes.GetProperty("partId").GetProperty("new").GetGuid());
        Assert.Equal("2026-02-01", changes.GetProperty("startsOn").GetProperty("new").GetString());
        Assert.False(changes.TryGetProperty("productId", out _));
    }

    [Theory]
    [InlineData(Role.Owner)]
    [InlineData(Role.Manager)]
    [InlineData(Role.Operator)]
    public async Task Every_staff_role_may_enter_a_rate(Role role)
    {
        using var operatorClient = await factory.CreateClientAsAsync(Role.Operator);
        var (product, part) = await ModelAndPartAsync(operatorClient);
        using var client = await factory.CreateClientAsAsync(role);

        var response = await client.PostAsJsonAsync(Rates, new { productId = product, partId = part, amount = 10_000, startsOn = "2026-01-01" }, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5000)]
    public async Task A_rate_of_zero_or_less_is_refused_on_the_amount_field(long amount)
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, part) = await ModelAndPartAsync(client);

        var response = await client.PostAsJsonAsync(Rates, new { productId = product, partId = part, amount, startsOn = "2026-01-01" }, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single((await response.Body()).GetProperty("errors").EnumerateArray());
        Assert.Equal("amount", error.GetProperty("field").GetString());
        Assert.Equal("validation.too_small", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_rate_needs_a_model_a_part_an_amount_and_a_start_date()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var response = await client.PostAsJsonAsync(Rates, new { }, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var fields = (await response.Body()).GetProperty("errors").EnumerateArray()
            .Select(error => (error.GetProperty("field").GetString(), error.GetProperty("code").GetString()))
            .Order()
            .ToList();
        Assert.Equal(
            [
                ("amount", "validation.required"),
                ("partId", "validation.required"),
                ("productId", "validation.required"),
                ("startsOn", "validation.required"),
            ],
            fields);
    }

    [Fact]
    public async Task A_rate_for_a_missing_model_or_part_is_not_found()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (product, part) = await ModelAndPartAsync(client);
        var missing = Guid.CreateVersion7();

        var noModel = await client.PostAsJsonAsync(Rates, new { productId = missing, partId = part, amount = 1, startsOn = "2026-01-01" }, Cancel);
        var noPart = await client.PostAsJsonAsync(Rates, new { productId = product, partId = missing, amount = 1, startsOn = "2026-01-01" }, Cancel);
        var noCard = await client.GetAsync($"{Rates}?productId={missing}", Cancel);
        var noHistory = await client.GetAsync($"{Rates}/history?productId={product}&partId={missing}", Cancel);

        Assert.Equal("production.product_not_found", await noModel.ErrorCode());
        Assert.Equal("production.part_not_found", await noPart.ErrorCode());
        Assert.Equal("production.product_not_found", await noCard.ErrorCode());
        Assert.Equal("production.part_not_found", await noHistory.ErrorCode());
        Assert.All([noModel, noPart, noCard, noHistory], response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }

    [Fact]
    public async Task An_anonymous_caller_cannot_read_or_enter_rates()
    {
        using var client = factory.CreateBrowserClient();

        var read = await client.GetAsync($"{Rates}?productId={Guid.CreateVersion7()}", Cancel);
        var enter = await client.PostAsJsonAsync(Rates, new { }, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, read.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, enter.StatusCode);
    }

    [Fact]
    public async Task The_migration_drops_the_rates_per_stage_and_the_table_stays_append_only()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();

        // The database as it was before 2.0c, with one rate per stage in it.
        await migrator.MigrateAsync("20261128220052_AddProductParts", Cancel);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        await using (var insert = new NpgsqlCommand(
            """
            INSERT INTO products (id, number, category_id, is_active, created_at) VALUES (@model, 101, NULL, TRUE, now());
            INSERT INTO piece_rates (id, product_id, stage_id, amount, currency, starts_on, entered_at)
            SELECT @rate, @model, id, 500000, 'IRR', DATE '2026-01-01', now() FROM stages ORDER BY position LIMIT 1;
            """,
            connection))
        {
            insert.Parameters.AddWithValue("model", Guid.CreateVersion7());
            insert.Parameters.AddWithValue("rate", Guid.CreateVersion7());
            Assert.Equal(2, await insert.ExecuteNonQueryAsync(Cancel));
        }

        await migrator.MigrateAsync(cancellationToken: Cancel);

        Assert.False(await db.PieceRates.AnyAsync(Cancel));

        // Its truncate trigger was switched off for the migration only: both are on again.
        await using (var triggers = new NpgsqlCommand(
            "SELECT tgname, tgenabled FROM pg_trigger WHERE tgrelid = 'piece_rates'::regclass AND NOT tgisinternal ORDER BY tgname",
            connection))
        await using (var reader = await triggers.ExecuteReaderAsync(Cancel))
        {
            var states = new List<(string, char)>();
            while (await reader.ReadAsync(Cancel))
            {
                states.Add((reader.GetString(0), reader.GetChar(1)));
            }

            Assert.Equal([("piece_rates_no_truncate", 'O'), ("piece_rates_no_update_or_delete", 'O')], states);
        }

        await using var truncate = new NpgsqlCommand("TRUNCATE piece_rates", connection);
        var refused = await Assert.ThrowsAsync<PostgresException>(() => truncate.ExecuteNonQueryAsync(Cancel));
        Assert.Contains("piece_rates is append-only", refused.MessageText, StringComparison.Ordinal);
    }

    /// <summary>A new model with one outside part, «تنه», sewn by a contractor.</summary>
    private static async Task<(Guid Product, Guid Part)> ModelAndPartAsync(HttpClient client)
    {
        var (product, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف دوشی") });
        return (product, await client.AddOutsidePartAsync(product, "تنه"));
    }

    private static Guid PartId(JsonElement rate) => rate.GetProperty("part").GetProperty("id").GetGuid();

    private static long? Amount(JsonElement rate) =>
        rate.GetProperty("amount") is { ValueKind: JsonValueKind.Number } amount ? amount.GetInt64() : null;

    /// <summary>The amount and start date of one part's rate on a day; both null when it has none.</summary>
    private static async Task<(long? Amount, string? StartsOn)> RateOn(HttpClient client, Guid product, Guid part, string day)
    {
        var response = await client.GetAsync($"{Rates}?productId={product}&on={day}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var rate = Assert.Single((await response.Body()).GetProperty("parts").EnumerateArray(), p => PartId(p) == part);
        var amount = rate.GetProperty("amount");
        return amount.ValueKind == JsonValueKind.Null
            ? (null, null)
            : (amount.GetInt64(), rate.GetProperty("startsOn").GetString());
    }

    private static async Task<List<JsonElement>> History(HttpClient client, string query)
    {
        var response = await client.GetAsync($"{Rates}/history?{query}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Body()).EnumerateArray().ToList();
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

internal static class PieceRateApi
{
    /// <summary>Enters a rate for one of the model's parts and returns its id; fails the test if it is refused.</summary>
    public static async Task<Guid> AddRateAsync(this HttpClient client, Guid product, Guid part, long amount, string startsOn)
    {
        var response = await client.PostAsJsonAsync(
            "/panel/production/rates", new { productId = product, partId = part, amount, startsOn }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Body()).GetProperty("id").GetGuid();
    }

    /// <summary>Adds an outside part sewn by a contractor (the seeded «دوخت») and returns its id.</summary>
    public static async Task<Guid> AddOutsidePartAsync(this HttpClient client, Guid product, string name)
    {
        var parts = await client.AddPartAsync(product, name, "outside", await client.SeededStageAsync("دوخت"));
        return parts.Single(p => p.GetProperty("name").GetString() == name && p.GetProperty("isActive").GetBoolean())
            .GetProperty("id").GetGuid();
    }

    /// <summary>Every part of the model, as the parts card lists them.</summary>
    public static async Task<List<JsonElement>> PartsOfAsync(this HttpClient client, Guid product)
    {
        var response = await client.GetAsync($"/panel/production/products/{product}/parts", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Body()).EnumerateArray().ToList();
    }
}
