using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Production;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>
/// Production orders (ADR 0034): opened, changed while open, closed and reopened, and a save from
/// a stale page refused (Q.13). Each test makes its own model and orders, because the tests of a
/// class share one database.
/// </summary>
public sealed class ProductionOrderTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Orders = "/panel/production/orders";

    /// <summary>Far enough ahead that the fake clock, which only moves forward, never passes it.</summary>
    private const string Due = "2099-03-20";

    [Fact]
    public async Task An_order_is_opened_changed_while_open_and_closed()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);

        var opened = await OpenAsync(client, model.Id, Due, (model.Bags[1], 100), (model.Bags[0], 150));

        Assert.Equal(1, opened.GetProperty("revision").GetInt32());
        Assert.Equal("open", opened.GetProperty("status").GetString());
        Assert.Equal(Due, opened.GetProperty("dueOn").GetString());
        Assert.Equal(JsonValueKind.Null, opened.GetProperty("closedAt").ValueKind);
        Assert.Equal(250, opened.GetProperty("totalQuantity").GetInt32());
        var product = opened.GetProperty("product");
        Assert.Equal(model.Id, product.GetProperty("id").GetGuid());
        Assert.Equal(model.Number, product.GetProperty("number").GetInt32());
        Assert.Equal(model.Name, product.GetProperty("name").GetString());

        // The lines in the order of the bags' SKUs, with the bag's names.
        var lines = opened.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal([model.Bags[0], model.Bags[1]], lines.Select(VariantId));
        Assert.Equal([150, 100], lines.Select(Quantity));
        Assert.Equal($"{model.Number}-1", lines[0].GetProperty("sku").GetString());
        Assert.Equal(model.FabricId, lines[0].GetProperty("fabric").GetProperty("id").GetGuid());
        Assert.Equal(model.ColourIds[0], lines[0].GetProperty("colour").GetProperty("id").GetGuid());
        Assert.True(lines[0].GetProperty("isActive").GetBoolean());

        // Read back as saved (the times only to the microsecond the database keeps).
        var id = Id(opened);
        var read = await GetAsync(client, id);
        Assert.Equal(opened.GetProperty("number").GetInt32(), read.GetProperty("number").GetInt32());
        Assert.Equal(1, read.GetProperty("revision").GetInt32());
        Assert.Equal(Due, read.GetProperty("dueOn").GetString());
        Assert.Equal(opened.GetProperty("product").ToString(), read.GetProperty("product").ToString());
        Assert.Equal(opened.GetProperty("lines").ToString(), read.GetProperty("lines").ToString());

        // Changed: one bag fewer, one more, another number and no due date.
        var changed = await client.PutAsJsonAsync(
            $"{Orders}/{id}", new { revision = 1, lines = Lines((model.Bags[0], 120), (model.Bags[2], 30)), dueOn = (string?)null }, Cancel);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var afterChange = await changed.Body();
        Assert.Equal(2, afterChange.GetProperty("revision").GetInt32());
        Assert.Equal(JsonValueKind.Null, afterChange.GetProperty("dueOn").ValueKind);
        Assert.Equal([model.Bags[0], model.Bags[2]], afterChange.GetProperty("lines").EnumerateArray().Select(VariantId));
        Assert.Equal(150, afterChange.GetProperty("totalQuantity").GetInt32());

        var closed = await client.PostAsJsonAsync($"{Orders}/{id}/close", new { revision = 2 }, Cancel);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        var afterClose = await closed.Body();
        Assert.Equal("closed", afterClose.GetProperty("status").GetString());
        Assert.Equal(3, afterClose.GetProperty("revision").GetInt32());
        Assert.Equal(factory.Time.GetUtcNow(), afterClose.GetProperty("closedAt").GetDateTimeOffset());

        var refused = await client.PutAsJsonAsync($"{Orders}/{id}", new { revision = 3, lines = Lines((model.Bags[0], 1)) }, Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("production.order_closed", await refused.ErrorCode());

        var reopened = await client.PostAsJsonAsync($"{Orders}/{id}/reopen", new { revision = 3 }, Cancel);
        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
        var afterReopen = await reopened.Body();
        Assert.Equal("open", afterReopen.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, afterReopen.GetProperty("closedAt").ValueKind);
        Assert.Equal(4, afterReopen.GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task Order_numbers_follow_one_another()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var model = await NewModelAsync(client);

        var first = (await OpenAsync(client, model.Id, null, (model.Bags[0], 10))).GetProperty("number").GetInt32();
        var second = (await OpenAsync(client, model.Id, null, (model.Bags[0], 10))).GetProperty("number").GetInt32();

        Assert.True(first >= ProductionOrder.FirstNumber);
        Assert.Equal(first + 1, second);
    }

    [Fact]
    public async Task A_save_from_a_stale_page_is_refused_and_changes_nothing()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var id = Id(await OpenAsync(client, model.Id, Due, (model.Bags[0], 150)));

        // Another user saves first, from the same revision.
        var first = await client.PutAsJsonAsync($"{Orders}/{id}", new { revision = 1, lines = Lines((model.Bags[0], 140)), dueOn = Due }, Cancel);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var stale = await client.PutAsJsonAsync($"{Orders}/{id}", new { revision = 1, lines = Lines((model.Bags[1], 5)) }, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("production.order_changed", await stale.ErrorCode());

        var staleClose = await client.PostAsJsonAsync($"{Orders}/{id}/close", new { revision = 1 }, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, staleClose.StatusCode);
        Assert.Equal("production.order_changed", await staleClose.ErrorCode());

        var order = await GetAsync(client, id);
        Assert.Equal(2, order.GetProperty("revision").GetInt32());
        Assert.Equal("open", order.GetProperty("status").GetString());
        Assert.Equal([140], order.GetProperty("lines").EnumerateArray().Select(Quantity));
        Assert.Equal(Due, order.GetProperty("dueOn").GetString());
    }

    [Fact]
    public async Task Of_several_saves_at_the_same_moment_from_one_revision_only_one_is_kept()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var id = Id(await OpenAsync(client, model.Id, null, (model.Bags[0], 100)));

        var saves = await Task.WhenAll(Enumerable.Range(1, 5).Select(quantity =>
            client.PutAsJsonAsync($"{Orders}/{id}", new { revision = 1, lines = Lines((model.Bags[0], quantity)) }, Cancel)));

        var kept = Assert.Single(saves, save => save.StatusCode == HttpStatusCode.OK);
        Assert.All(saves.Where(save => save != kept), save => Assert.Equal(HttpStatusCode.Conflict, save.StatusCode));
        foreach (var refused in saves.Where(save => save != kept))
        {
            Assert.Equal("production.order_changed", await refused.ErrorCode());
        }

        var order = await GetAsync(client, id);
        Assert.Equal(2, order.GetProperty("revision").GetInt32());
        Assert.Equal((await kept.Body()).GetProperty("lines").ToString(), order.GetProperty("lines").ToString());
    }

    [Fact]
    public async Task The_database_refuses_a_second_save_from_the_same_loaded_copy()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var id = Id(await OpenAsync(client, model.Id, null, (model.Bags[0], 100)));
        var today = new DateOnly(2000, 1, 1);

        await using var firstScope = factory.Services.CreateAsyncScope();
        await using var secondScope = factory.Services.CreateAsyncScope();
        var firstDb = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondDb = secondScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var first = await firstDb.ProductionOrders.Include(o => o.Lines).SingleAsync(o => o.Id == id, Cancel);
        var second = await secondDb.ProductionOrders.Include(o => o.Lines).SingleAsync(o => o.Id == id, Cancel);

        // Both copies pass the Domain's check, as two requests loaded at the same moment would.
        // Each changes only a line: the revision is what puts the order's own row in the save.
        Assert.True(first.Change(1, [new(model.Bags[0], 90)], null, today, started: false).IsSuccess);
        Assert.True(second.Change(1, [new(model.Bags[0], 80)], null, today, started: false).IsSuccess);
        await firstDb.SaveChangesAsync(Cancel);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync(Cancel));
        Assert.Equal([90], (await GetAsync(client, id)).GetProperty("lines").EnumerateArray().Select(Quantity));
    }

    [Fact]
    public async Task A_bag_must_be_one_of_the_models_bags_and_in_use()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var other = await NewModelAsync(client);

        var foreign = await client.PostAsJsonAsync(Orders, OpenBody(model.Id, null, (other.Bags[0], 10)), Cancel);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal("production.variant_not_found", await foreign.ErrorCode());

        await client.DeactivateAsync($"/panel/catalog/products/{model.Id}/variants/{model.Bags[0]}");
        var switchedOff = await client.PostAsJsonAsync(Orders, OpenBody(model.Id, null, (model.Bags[0], 10)), Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, switchedOff.StatusCode);
        Assert.Equal("production.variant_inactive", await switchedOff.ErrorCode());

        // A bag is in use only while its colour is too (ADR 0023).
        await client.DeactivateAsync($"/panel/catalog/colours/{model.ColourIds[1]}");
        var colourOff = await client.PostAsJsonAsync(Orders, OpenBody(model.Id, null, (model.Bags[1], 10)), Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, colourOff.StatusCode);
        Assert.Equal("production.variant_inactive", await colourOff.ErrorCode());

        var missingModel = await client.PostAsJsonAsync(Orders, OpenBody(Guid.CreateVersion7(), null, (model.Bags[2], 10)), Cancel);
        Assert.Equal(HttpStatusCode.NotFound, missingModel.StatusCode);
        Assert.Equal("production.product_not_found", await missingModel.ErrorCode());

        await client.DeactivateAsync($"/panel/catalog/products/{model.Id}");
        var modelOff = await client.PostAsJsonAsync(Orders, OpenBody(model.Id, null, (model.Bags[2], 10)), Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, modelOff.StatusCode);
        Assert.Equal("production.product_inactive", await modelOff.ErrorCode());
    }

    [Fact]
    public async Task A_bag_switched_off_after_it_was_ordered_stays_but_none_is_newly_added()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var id = Id(await OpenAsync(client, model.Id, null, (model.Bags[0], 50)));
        await client.DeactivateAsync($"/panel/catalog/products/{model.Id}/variants/{model.Bags[0]}");
        await client.DeactivateAsync($"/panel/catalog/products/{model.Id}/variants/{model.Bags[1]}");

        var kept = await client.PutAsJsonAsync($"{Orders}/{id}", new { revision = 1, lines = Lines((model.Bags[0], 40)), dueOn = Due }, Cancel);
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        var line = Assert.Single((await kept.Body()).GetProperty("lines").EnumerateArray());
        Assert.False(line.GetProperty("isActive").GetBoolean());

        var added = await client.PutAsJsonAsync($"{Orders}/{id}", new { revision = 2, lines = Lines((model.Bags[0], 40), (model.Bags[1], 5)) }, Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, added.StatusCode);
        Assert.Equal("production.variant_inactive", await added.ErrorCode());

        // A new bag on an order of a model switched off since is new work too.
        await client.DeactivateAsync($"/panel/catalog/products/{model.Id}");
        var onInactiveModel = await client.PutAsJsonAsync($"{Orders}/{id}", new { revision = 2, lines = Lines((model.Bags[0], 40), (model.Bags[2], 5)) }, Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, onInactiveModel.StatusCode);
        Assert.Equal("production.product_inactive", await onInactiveModel.ErrorCode());

        Assert.Equal(2, (await GetAsync(client, id)).GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task Wrong_lines_a_past_due_date_and_a_missing_revision_are_refused_by_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);

        Assert.Equal("production.order_bags_required", await FieldCodeAsync(
            await client.PostAsJsonAsync(Orders, new { productId = model.Id, lines = Array.Empty<object>() }, Cancel), "lines"));
        Assert.Equal("production.order_bag_duplicate", await FieldCodeAsync(
            await client.PostAsJsonAsync(Orders, OpenBody(model.Id, null, (model.Bags[0], 1), (model.Bags[0], 2)), Cancel), "lines"));
        Assert.Equal("validation.out_of_range", await FieldCodeAsync(
            await client.PostAsJsonAsync(Orders, OpenBody(model.Id, null, (model.Bags[0], 0)), Cancel), "lines[0].quantity"));
        Assert.Equal("validation.out_of_range", await FieldCodeAsync(
            await client.PostAsJsonAsync(Orders, OpenBody(model.Id, null, (model.Bags[0], ProductionOrder.MaxQuantity + 1)), Cancel), "lines[0].quantity"));

        var past = await client.PostAsJsonAsync(Orders, OpenBody(model.Id, "2000-01-01", (model.Bags[0], 1)), Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
        Assert.Equal("production.due_date_past", await past.ErrorCode());

        var id = Id(await OpenAsync(client, model.Id, null, (model.Bags[0], 1)));
        Assert.Equal("validation.required", await FieldCodeAsync(
            await client.PutAsJsonAsync($"{Orders}/{id}", new { lines = Lines((model.Bags[0], 2)) }, Cancel), "revision"));
        Assert.Equal("validation.required", await FieldCodeAsync(
            await client.PostAsJsonAsync($"{Orders}/{id}/close", new { }, Cancel), "revision"));
    }

    [Fact]
    public async Task An_unknown_order_is_not_found()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var missing = Guid.CreateVersion7();

        var get = await client.GetAsync($"{Orders}/{missing}", Cancel);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal("production.order_not_found", await get.ErrorCode());

        var close = await client.PostAsJsonAsync($"{Orders}/{missing}/close", new { revision = 1 }, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, close.StatusCode);
    }

    [Fact]
    public async Task Opening_and_changing_an_order_are_audited_without_the_revision()
    {
        using var client = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var model = await NewModelAsync(client);
        var opened = await OpenAsync(client, model.Id, Due, (model.Bags[0], 150), (model.Bags[1], 100));
        var id = Id(opened);
        var navyLine = (await LineIdsAsync(id))[model.Bags[1]];
        factory.Time.Advance(TimeSpan.FromMinutes(1));

        var changed = await client.PutAsJsonAsync($"{Orders}/{id}", new { revision = 1, lines = Lines((model.Bags[0], 120)), dueOn = Due }, Cancel);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var blackLine = (await LineIdsAsync(id))[model.Bags[0]];

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var orderEntry = Assert.Single(await EntriesAsync(db, "production_orders", id));
        Assert.Equal(AuditAction.Created, orderEntry.Action);
        Assert.Equal(session.User.Id, orderEntry.UserId);
        using (var changes = JsonDocument.Parse(orderEntry.Changes))
        {
            Assert.Equal(model.Id, changes.RootElement.GetProperty("productId").GetProperty("new").GetGuid());
            Assert.Equal("Open", changes.RootElement.GetProperty("status").GetProperty("new").GetString());
            Assert.False(changes.RootElement.TryGetProperty("revision", out _));
        }

        // The line of the bag kept shows its number changed; the bag taken off, its line deleted.
        var blackEntries = await EntriesAsync(db, "production_order_lines", blackLine);
        Assert.Equal([AuditAction.Created, AuditAction.Updated], blackEntries.Select(e => e.Action));
        using (var changes = JsonDocument.Parse(blackEntries[1].Changes))
        {
            var quantity = changes.RootElement.GetProperty("quantity");
            Assert.Equal(150, quantity.GetProperty("old").GetInt32());
            Assert.Equal(120, quantity.GetProperty("new").GetInt32());
        }

        var navyEntries = await EntriesAsync(db, "production_order_lines", navyLine);
        Assert.Equal([AuditAction.Created, AuditAction.Deleted], navyEntries.Select(e => e.Action));
    }

    [Fact]
    public async Task The_list_shows_open_orders_first_then_closed_ones_each_newest_first()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var first = await OpenAsync(client, model.Id, Due, (model.Bags[0], 150), (model.Bags[1], 100));
        var second = await OpenAsync(client, model.Id, null, (model.Bags[0], 10));
        var third = await OpenAsync(client, model.Id, null, (model.Bags[2], 5));
        var closed = await client.PostAsJsonAsync($"{Orders}/{Id(second)}/close", new { revision = 1 }, Cancel);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);

        var page = await SearchAsync(client, model.Name);

        Assert.Equal([Id(third), Id(first), Id(second)], page.Ids());
        var item = page.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == Id(first));
        Assert.Equal(first.GetProperty("number").GetInt32(), item.GetProperty("number").GetInt32());
        Assert.Equal(model.Name, item.GetProperty("product").GetProperty("name").GetString());
        Assert.Equal(250, item.GetProperty("totalQuantity").GetInt32());
        Assert.Equal(2, item.GetProperty("bagCount").GetInt32());
        Assert.Equal(Due, item.GetProperty("dueOn").GetString());
        Assert.Equal("open", item.GetProperty("status").GetString());
    }

    [Fact]
    public async Task An_order_is_found_by_its_number_or_its_models_number_typed_in_persian_digits()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var order = await OpenAsync(client, model.Id, null, (model.Bags[0], 10));

        var byOrderNumber = await SearchAsync(client, PersianDigits(order.GetProperty("number").GetInt32()));
        Assert.Contains(Id(order), byOrderNumber.Ids());

        var byModelNumber = await SearchAsync(client, PersianDigits(model.Number));
        Assert.Contains(Id(order), byModelNumber.Ids());
    }

    [Fact]
    public async Task Every_staff_role_works_with_orders_and_nobody_else()
    {
        foreach (var role in new[] { Role.Owner, Role.Manager, Role.Operator })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var model = await NewModelAsync(staff);
            Assert.Equal(HttpStatusCode.OK, (await staff.PostAsJsonAsync(Orders, OpenBody(model.Id, null, (model.Bags[0], 1)), Cancel)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(Orders, Cancel)).StatusCode);
        }

        using var anonymous = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Orders, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Orders, new { }, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Orders}/{Guid.CreateVersion7()}", Cancel)).StatusCode);
    }

    private static Guid Id(JsonElement order) => order.GetProperty("id").GetGuid();

    private static Guid VariantId(JsonElement line) => line.GetProperty("variantId").GetGuid();

    private static int Quantity(JsonElement line) => line.GetProperty("quantity").GetInt32();

    private static string PersianDigits(int number) =>
        string.Concat(number.ToString(CultureInfo.InvariantCulture).Select(digit => (char)('۰' + (digit - '0'))));

    private static object[] Lines(params (Guid Bag, int Quantity)[] lines) =>
        lines.Select(line => (object)new { variantId = line.Bag, quantity = line.Quantity }).ToArray();

    private static object OpenBody(Guid productId, string? dueOn, params (Guid Bag, int Quantity)[] lines) =>
        new { productId, lines = Lines(lines), dueOn };

    private static async Task<JsonElement> OpenAsync(HttpClient client, Guid productId, string? dueOn, params (Guid Bag, int Quantity)[] lines)
    {
        var response = await client.PostAsJsonAsync(Orders, OpenBody(productId, dueOn, lines), Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"{Orders}/{id}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<JsonElement> SearchAsync(HttpClient client, string search)
    {
        var response = await client.GetAsync($"{Orders}?search={Uri.EscapeDataString(search)}&pageSize=100", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<string?> FieldCodeAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Body()).GetProperty("errors").EnumerateArray();
        return errors.Single(error => error.GetProperty("field").GetString() == field).GetProperty("code").GetString();
    }

    private static Task<List<AuditEntry>> EntriesAsync(AppDbContext db, string table, Guid id)
    {
        var entityId = id.ToString();
        return db.AuditEntries.AsNoTracking()
            .Where(e => e.EntityType == table && e.EntityId == entityId)
            .OrderBy(e => e.OccurredAt)
            .ThenBy(e => e.Id)
            .ToListAsync(Cancel);
    }

    /// <summary>The ids of the order's line rows, by bag; the API answers bags, not line rows.</summary>
    private async Task<Dictionary<Guid, Guid>> LineIdsAsync(Guid orderId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var order = await db.ProductionOrders.AsNoTracking().Include(o => o.Lines).SingleAsync(o => o.Id == orderId, Cancel);
        return order.Lines.ToDictionary(line => line.VariantId, line => line.Id);
    }

    /// <summary>A model in one fabric and three colours, three bags in the order of their SKUs.</summary>
    private static async Task<Model> NewModelAsync(HttpClient client)
    {
        var fabric = await client.CreateFabricAsync();
        var colours = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            colours.Add(await client.CreateColourAsync());
        }

        var name = CatalogApi.UniqueName("کوله");
        var (id, number) = await client.CreateProductAsync(new
        {
            name,
            variants = colours.Select(colour => new { fabricId = fabric, colourId = colour }).ToArray(),
        });

        var product = await (await client.GetAsync($"/panel/catalog/products/{id}", Cancel)).Body();
        var bags = product.GetProperty("variants").EnumerateArray().Select(variant => variant.GetProperty("id").GetGuid()).ToList();
        return new Model(id, number, name, fabric, colours, bags);
    }

    private sealed record Model(Guid Id, int Number, string Name, Guid FabricId, IReadOnlyList<Guid> ColourIds, IReadOnlyList<Guid> Bags);
}
