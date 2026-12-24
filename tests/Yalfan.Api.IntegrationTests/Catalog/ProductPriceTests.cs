using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// What the store sells a model for (task 11.5, ADR 0079): typed in the panel, never over a price its page
/// was not showing, told to the owner, and shown on the store's Persian pages alone.
/// </summary>
public sealed class ProductPriceTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Products = "/panel/catalog/products";

    private readonly HttpClient _visitor = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task A_new_model_has_no_price_and_every_staff_role_sets_changes_and_removes_it()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        Assert.Null(PriceOf(await (await office.GetAsync($"{Products}/{id}", Cancel)).Body()));

        long? shown = null;
        foreach (var (role, amount) in new (Role, long?)[] { (Role.Operator, 38_000_000), (Role.Manager, 41_500_000), (Role.Owner, null), (Role.Operator, 1) })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var saved = await PutAsync(staff, id, amount, shown);

            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            Assert.Equal(amount, PriceOf(await saved.Body()));
            Assert.Equal(amount, PriceOf(await (await staff.GetAsync($"{Products}/{id}", Cancel)).Body()));
            shown = amount;
        }
    }

    [Fact]
    public async Task A_price_is_never_changed_from_a_page_that_shows_another_one()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(office, id, 38_000_000, shown: null)).StatusCode);

        // Two pages opened before the price was typed, and one that shows a price it never had.
        foreach (var (amount, shown) in new (long?, long?)[] { (3_800_000, null), (null, null), (40_000_000, 37_000_000) })
        {
            var stale = await PutAsync(office, id, amount, shown);
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            Assert.Equal("catalog.price_changed", await stale.ErrorCode());
        }

        Assert.Equal(38_000_000, PriceOf(await (await office.GetAsync($"{Products}/{id}", Cancel)).Body()));
    }

    [Fact]
    public async Task A_price_removed_at_any_moment_of_another_save_answers_that_it_changed()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var moment = new CommandMoment();

        // The same API on the same database, its requests' commands watched (as LedgerTests, 3.9e).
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
        late.DefaultRequestHeaders.Authorization = office.DefaultRequestHeaders.Authorization;

        // Removed before the first command of the save, then before the second, and so on to its own UPDATE,
        // which would leave an amount with no currency.
        var answers = new List<(string Before, HttpStatusCode Status, string? Code)>();
        do
        {
            var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
            await PutAsync(office, id, 38_000_000, shown: null);
            moment.Before(answers.Count + 1, async () =>
                Assert.Equal(HttpStatusCode.OK, (await PutAsync(office, id, null, shown: 38_000_000)).StatusCode));

            var refused = await PutAsync(late, id, 42_000_000, shown: 38_000_000);

            answers.Add((Assert.IsType<string>(moment.Command), refused.StatusCode, await refused.ErrorCode()));
            Assert.Null(PriceOf(await (await office.GetAsync($"{Products}/{id}", Cancel)).Body()));
        }
        while (!answers[^1].Before.Contains("UPDATE products", StringComparison.Ordinal));

        Assert.All(answers, answer => Assert.Equal((HttpStatusCode.Conflict, "catalog.price_changed"), (answer.Status, answer.Code)));
    }

    [Theory]
    [InlineData(0L, "catalog.price_not_positive")]
    [InlineData(-38_000_000L, "catalog.price_not_positive")]
    [InlineData(Product.MaxPrice + 1, "catalog.price_too_large")]
    public async Task A_price_that_cannot_be_is_refused_at_its_field(long amount, string code)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });

        var refused = await PutAsync(office, id, amount, shown: null);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(code, await refused.FieldCodeAsync("amount"));
        Assert.Null(PriceOf(await (await office.GetAsync($"{Products}/{id}", Cancel)).Body()));
    }

    [Fact]
    public async Task Only_staff_set_a_price_and_only_a_models()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        using var contractor = await factory.NewAppContractorAsync(office);

        Assert.Equal(HttpStatusCode.Forbidden, (await PutAsync(contractor.App, id, 1_000, shown: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PutAsync(_visitor, id, 1_000, shown: null)).StatusCode);

        var missing = await PutAsync(office, Guid.CreateVersion7(), 1_000, shown: null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("catalog.product_not_found", await missing.ErrorCode());
    }

    [Fact]
    public async Task The_store_shows_the_price_on_its_persian_pages_alone()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, number) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await office.NewBagAsync(id);
        await office.PostAsync($"{Products}/{id}/show-in-store", null, Cancel);

        // Still in the store with no price typed: its page says to ask the workshop.
        Assert.Null(PriceOf(await BagAsync("fa", number)));
        Assert.Null(PriceOf(await SummaryAsync("fa", number)));

        await PutAsync(office, id, 38_000_000, shown: null);

        Assert.Equal(38_000_000, PriceOf(await BagAsync("fa", number)));
        Assert.Equal(38_000_000, PriceOf(await SummaryAsync("fa", number)));
        foreach (var locale in new[] { "ar", "en" })
        {
            Assert.Null(PriceOf(await BagAsync(locale, number)));
            Assert.Null(PriceOf(await SummaryAsync(locale, number)));

            // Nor anywhere else in the answer, under another name.
            Assert.DoesNotContain("38000000", await _visitor.GetStringAsync($"/store/{locale}/bags/{number}", Cancel), StringComparison.Ordinal);
            Assert.DoesNotContain("38000000", await _visitor.GetStringAsync($"/store/{locale}/catalog", Cancel), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Each_change_of_a_price_is_audited_with_the_old_one_the_new_one_and_who()
    {
        using var client = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });

        await PutAsync(client, id, 38_000_000, shown: null);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await PutAsync(client, id, 41_500_000, shown: 38_000_000);
        factory.Time.Advance(TimeSpan.FromSeconds(1));

        // The same price again changes nothing, so nothing is said of it.
        await PutAsync(client, id, 41_500_000, shown: 41_500_000);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await PutAsync(client, id, null, shown: 41_500_000);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entityId = id.ToString();
        var updates = await db.AuditEntries.AsNoTracking()
            .Where(e => e.Action == AuditAction.Updated && e.EntityType == "products" && e.EntityId == entityId)
            .OrderBy(e => e.OccurredAt)
            .ToListAsync(Cancel);

        Assert.All(updates, update => Assert.Equal(session.User.Id, update.UserId));
        Assert.Equal<(long?, long?)>([(null, 38_000_000), (38_000_000, 41_500_000), (41_500_000, null)], updates.Select(update =>
        {
            using var changes = JsonDocument.Parse(update.Changes);
            var price = changes.RootElement.GetProperty("price");
            return (Amount(price.GetProperty("old")), Amount(price.GetProperty("new")));
        }));
    }

    [Theory]
    [InlineData("update products set price = 0, price_currency = 'IRR' where id = @id")]
    [InlineData("update products set price = 38000000 where id = @id")]
    [InlineData("update products set price_currency = 'IRR' where id = @id")]
    [InlineData("update products set price = 100, price_currency = 'USD' where id = @id")]
    public async Task The_database_keeps_a_price_whole_positive_and_in_rial(string sql)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
        Assert.Equal("ck_products_price", refused.ConstraintName);
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, Guid id, long? amount, long? shown) =>
        client.PutAsJsonAsync($"{Products}/{id}/price", new { amount, shown }, Cancel);

    private async Task<JsonElement> BagAsync(string locale, int number) =>
        await (await _visitor.GetAsync($"/store/{locale}/bags/{number}", Cancel)).Body();

    private async Task<JsonElement> SummaryAsync(string locale, int number) =>
        (await (await _visitor.GetAsync($"/store/{locale}/catalog", Cancel)).Body())
            .GetProperty("bags").EnumerateArray()
            .Single(bag => bag.GetProperty("number").GetInt32() == number);

    private static long? PriceOf(JsonElement model) => Amount(model.GetProperty("price"));

    private static long? Amount(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetInt64();
}
