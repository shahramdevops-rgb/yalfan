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
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>
/// Each model's own parts, done outside or inside (ADR 0033). Each test makes its own model,
/// because the tests of a class share one database.
/// </summary>
public sealed class ProductPartTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string[] Workshop = ["اتوکاری", "یراق‌آلات و نصب", "بسته‌بندی"];

    /// <summary>«دسته» above «تنه», «بسته‌بندی» first among the inside parts.</summary>
    private static readonly string[] Dragged = ["دسته", "تنه", "بسته‌بندی", "اتوکاری", "یراق‌آلات و نصب"];

    [Fact]
    public async Task A_new_model_starts_with_the_three_inside_parts()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);

        var parts = await PartsAsync(client, model);

        Assert.Equal(Workshop, parts.Select(Name));
        Assert.All(parts, part =>
        {
            Assert.Equal("inside", part.GetProperty("place").GetString());
            Assert.Equal(JsonValueKind.Null, part.GetProperty("stage").ValueKind);
            Assert.True(part.GetProperty("isActive").GetBoolean());
        });
    }

    [Fact]
    public async Task An_outside_part_is_listed_before_the_inside_ones_with_its_kind_of_work()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var sewing = await client.SeededStageAsync("دوخت");

        var response = await client.PostAsJsonAsync(PartsOf(model), new { name = "  تنه   كيف ", place = "outside", stageId = sewing }, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var parts = (await response.Body()).EnumerateArray().ToList();
        Assert.Equal(["تنه کیف", .. Workshop], parts.Select(Name));
        Assert.Equal("outside", parts[0].GetProperty("place").GetString());
        var stage = parts[0].GetProperty("stage");
        Assert.Equal(sewing, stage.GetProperty("id").GetGuid());
        Assert.Equal("دوخت", stage.GetProperty("name").GetString());
        Assert.True(stage.GetProperty("isActive").GetBoolean());

        // Another outside part goes to the end of the outside ones, an inside one to the very end.
        await client.AddPartAsync(model, "دسته", "outside", sewing);
        var last = await client.AddPartAsync(model, "نخ‌گیری", "inside");
        Assert.Equal(["تنه کیف", "دسته", .. Workshop, "نخ‌گیری"], last.Select(Name));
    }

    [Fact]
    public async Task An_outside_part_needs_a_kind_of_work_and_an_inside_part_takes_none()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var sewing = await client.SeededStageAsync("دوخت");

        var noStage = await client.PostAsJsonAsync(PartsOf(model), new { name = "تنه", place = "outside" }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, noStage.StatusCode);
        Assert.Equal("production.part_stage_required", await noStage.ErrorCode());

        var insideWithStage = await client.PostAsJsonAsync(PartsOf(model), new { name = "اتوی نهایی", place = "inside", stageId = sewing }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, insideWithStage.StatusCode);
        Assert.Equal("production.part_stage_not_allowed", await insideWithStage.ErrorCode());

        var noPlace = await client.PostAsJsonAsync(PartsOf(model), new { name = "تنه" }, Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, noPlace.StatusCode);

        Assert.Equal(Workshop, (await PartsAsync(client, model)).Select(Name));
    }

    [Fact]
    public async Task A_part_is_refused_for_a_missing_or_deactivated_stage_or_model()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var retired = await client.CreateStageAsync(CatalogApi.UniqueName("پرس"));
        await client.DeactivateAsync($"/panel/production/stages/{retired}");

        var inactiveStage = await client.PostAsJsonAsync(PartsOf(model), new { name = "تنه", place = "outside", stageId = retired }, Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, inactiveStage.StatusCode);
        Assert.Equal("production.stage_inactive", await inactiveStage.ErrorCode());

        var missingStage = await client.PostAsJsonAsync(
            PartsOf(model), new { name = "تنه", place = "outside", stageId = Guid.CreateVersion7() }, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, missingStage.StatusCode);
        Assert.Equal("production.stage_not_found", await missingStage.ErrorCode());

        var missingModel = await client.PostAsJsonAsync(PartsOf(Guid.CreateVersion7()), new { name = "تنه", place = "inside" }, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, missingModel.StatusCode);
        Assert.Equal("production.product_not_found", await missingModel.ErrorCode());

        await client.DeactivateAsync($"/panel/catalog/products/{model}");
        var inactiveModel = await client.PostAsJsonAsync(PartsOf(model), new { name = "تنه", place = "inside" }, Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, inactiveModel.StatusCode);
        Assert.Equal("production.product_inactive", await inactiveModel.ErrorCode());
    }

    [Fact]
    public async Task A_name_is_used_once_among_a_models_active_parts_but_freely_across_models()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var other = await NewModelAsync(client);
        var sewing = await client.SeededStageAsync("دوخت");
        await client.AddPartAsync(model, "دسته", "outside", sewing);

        var twice = await client.PostAsJsonAsync(PartsOf(model), new { name = "دسته", place = "inside" }, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("production.part_name_taken", await twice.ErrorCode());

        Assert.Contains("دسته", (await client.AddPartAsync(other, "دسته", "outside", sewing)).Select(Name));
    }

    [Fact]
    public async Task A_part_on_the_wrong_side_is_switched_off_and_added_again_on_the_right_one()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var wrong = IdOf(await client.AddPartAsync(model, "دسته", "inside"), "دسته");

        var off = await client.PostAsync($"{PartsOf(model)}/{wrong}/deactivate", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.False(Find((await off.Body()).EnumerateArray(), wrong).GetProperty("isActive").GetBoolean());

        var parts = await client.AddPartAsync(model, "دسته", "outside", await client.SeededStageAsync("دوخت"));
        var right = parts.Single(part => Name(part) == "دسته" && part.GetProperty("isActive").GetBoolean());
        Assert.Equal("outside", right.GetProperty("place").GetString());

        // The switched-off one cannot come back while its name is in use.
        var back = await client.PostAsync($"{PartsOf(model)}/{wrong}/activate", null, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, back.StatusCode);
        Assert.Equal("production.part_name_taken", await back.ErrorCode());
    }

    [Fact]
    public async Task A_part_is_renamed_and_an_outside_part_given_another_kind_of_work()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var handleSewing = await client.CreateStageAsync(CatalogApi.UniqueName("دوخت دسته"));
        var handle = IdOf(await client.AddPartAsync(model, "دسته", "outside", await client.SeededStageAsync("دوخت")), "دسته");

        var renamed = await client.PutAsJsonAsync($"{PartsOf(model)}/{handle}", new { name = " دسته   دوشی " }, Cancel);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("دسته دوشی", Name(Find((await renamed.Body()).EnumerateArray(), handle)));

        var moved = await client.PutAsJsonAsync($"{PartsOf(model)}/{handle}/stage", new { stageId = handleSewing }, Cancel);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(handleSewing, Find((await moved.Body()).EnumerateArray(), handle).GetProperty("stage").GetProperty("id").GetGuid());

        var taken = await client.PutAsJsonAsync($"{PartsOf(model)}/{handle}", new { name = "بسته‌بندی" }, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("production.part_name_taken", await taken.ErrorCode());
    }

    [Fact]
    public async Task An_inside_part_takes_no_kind_of_work()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var ironing = IdOf(await PartsAsync(client, model), "اتوکاری");

        var response = await client.PutAsJsonAsync(
            $"{PartsOf(model)}/{ironing}/stage", new { stageId = await client.SeededStageAsync("دوخت") }, Cancel);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("production.part_inside", await response.ErrorCode());
    }

    [Fact]
    public async Task A_deactivated_stage_stays_on_its_parts_but_is_not_chosen_anew()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var retiring = await client.CreateStageAsync(CatalogApi.UniqueName("پرس"));
        var retired = await client.CreateStageAsync(CatalogApi.UniqueName("لبه‌گیری"));
        var body = IdOf(await client.AddPartAsync(model, "تنه", "outside", retiring), "تنه");
        await client.DeactivateAsync($"/panel/production/stages/{retiring}");
        await client.DeactivateAsync($"/panel/production/stages/{retired}");

        var kept = Find(await PartsAsync(client, model), body).GetProperty("stage");
        Assert.Equal(retiring, kept.GetProperty("id").GetGuid());
        Assert.False(kept.GetProperty("isActive").GetBoolean());

        var again = await client.PutAsJsonAsync($"{PartsOf(model)}/{body}/stage", new { stageId = retiring }, Cancel);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        var anew = await client.PutAsJsonAsync($"{PartsOf(model)}/{body}/stage", new { stageId = retired }, Cancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, anew.StatusCode);
        Assert.Equal("production.stage_inactive", await anew.ErrorCode());
    }

    [Fact]
    public async Task Parts_dragged_into_place_keep_their_side()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var sewing = await client.SeededStageAsync("دوخت");
        await client.AddPartAsync(model, "تنه", "outside", sewing);
        var parts = await client.AddPartAsync(model, "دسته", "outside", sewing);

        var order = Dragged.Select(name => IdOf(parts, name)).ToList();
        var response = await client.PutAsJsonAsync($"{PartsOf(model)}/order", new { partIds = order }, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(order, (await response.Body()).EnumerateArray().Select(part => part.GetProperty("id").GetGuid()));
        Assert.Equal(order, (await PartsAsync(client, model)).Select(part => part.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task An_order_made_from_an_old_copy_or_naming_another_models_part_is_refused()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var other = await NewModelAsync(client);
        var oldCopy = (await PartsAsync(client, model)).Select(part => part.GetProperty("id").GetGuid()).ToList();

        // Another user adds a part after this one loaded the list.
        await client.AddPartAsync(model, "تنه", "outside", await client.SeededStageAsync("دوخت"));
        var before = (await PartsAsync(client, model)).Select(Name).ToList();

        oldCopy.Reverse();
        var outdated = await client.PutAsJsonAsync($"{PartsOf(model)}/order", new { partIds = oldCopy }, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, outdated.StatusCode);
        Assert.Equal("production.part_order_outdated", await outdated.ErrorCode());

        var foreign = (await PartsAsync(client, other)).Select(part => part.GetProperty("id").GetGuid());
        var mixed = await client.PutAsJsonAsync($"{PartsOf(model)}/order", new { partIds = foreign }, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, mixed.StatusCode);

        Assert.Equal(before, (await PartsAsync(client, model)).Select(Name));
    }

    [Fact]
    public async Task A_part_is_reached_only_through_its_own_model()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(client);
        var other = await NewModelAsync(client);
        var ironing = IdOf(await PartsAsync(client, model), "اتوکاری");

        var renamed = await client.PutAsJsonAsync($"{PartsOf(other)}/{ironing}", new { name = "اتو" }, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, renamed.StatusCode);
        Assert.Equal("production.part_not_found", await renamed.ErrorCode());

        var off = await client.PostAsync($"{PartsOf(other)}/{ironing}/deactivate", null, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, off.StatusCode);

        var listed = await client.GetAsync(PartsOf(Guid.CreateVersion7()), Cancel);
        Assert.Equal(HttpStatusCode.NotFound, listed.StatusCode);
        Assert.Equal("production.product_not_found", await listed.ErrorCode());

        Assert.Equal("اتوکاری", Name(Find(await PartsAsync(client, model), ironing)));
    }

    [Fact]
    public async Task A_new_part_is_audited_with_its_side_and_kind_of_work()
    {
        using var client = factory.CreateBrowserClient();
        var operatorSession = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        var model = await NewModelAsync(client);
        var sewing = await client.SeededStageAsync("دوخت");
        var body = IdOf(await client.AddPartAsync(model, "تنه", "outside", sewing), "تنه");

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var partId = body.ToString();
        var entry = Assert.Single(await db.AuditEntries.AsNoTracking()
            .Where(e => e.EntityType == "product_parts" && e.EntityId == partId)
            .ToListAsync(Cancel));

        Assert.Equal(AuditAction.Created, entry.Action);
        Assert.Equal(operatorSession.User.Id, entry.UserId);
        using var changes = JsonDocument.Parse(entry.Changes);
        Assert.Equal("تنه", changes.RootElement.GetProperty("name").GetProperty("new").GetString());
        Assert.Equal("Outside", changes.RootElement.GetProperty("place").GetProperty("new").GetString());
        Assert.Equal(sewing, changes.RootElement.GetProperty("stageId").GetProperty("new").GetGuid());
    }

    [Theory]
    [InlineData(Role.Owner)]
    [InlineData(Role.Manager)]
    [InlineData(Role.Operator)]
    public async Task Every_staff_role_enters_parts(Role role)
    {
        using var client = await factory.CreateClientAsAsync(role);
        var model = await NewModelAsync(client);

        Assert.Contains("نخ‌گیری", (await client.AddPartAsync(model, "نخ‌گیری", "inside")).Select(Name));
    }

    [Fact]
    public async Task An_anonymous_caller_can_neither_read_nor_change_parts()
    {
        using var operatorClient = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(operatorClient);
        using var anonymous = factory.CreateBrowserClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(PartsOf(model), Cancel)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync(PartsOf(model), new { name = "تنه", place = "inside" }, Cancel)).StatusCode);
    }

    [Fact]
    public async Task The_migration_gives_the_models_already_entered_the_three_inside_parts()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();

        // The database as it was before parts, with one model in it.
        await migrator.MigrateAsync("20261125215334_UserLoginNumbers", Cancel);
        var model = Guid.CreateVersion7();
        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var insert = new NpgsqlCommand(
                "INSERT INTO products (id, number, category_id, is_active, created_at) VALUES (@id, 101, NULL, TRUE, now())",
                connection);
            insert.Parameters.AddWithValue("id", model);
            await insert.ExecuteNonQueryAsync(Cancel);
        }

        await migrator.MigrateAsync(cancellationToken: Cancel);

        var parts = await db.ProductParts.AsNoTracking().Where(part => part.ProductId == model).OrderBy(part => part.Position).ToListAsync(Cancel);
        Assert.Equal(Workshop, parts.Select(part => part.Name));
        Assert.All(parts, part =>
        {
            Assert.Equal(Yalfan.Domain.Production.PartPlace.Inside, part.Place);
            Assert.Null(part.StageId);
            Assert.True(part.IsActive);
            Assert.Equal(7, part.Id.Version);
        });
    }

    private static string PartsOf(Guid model) => $"/panel/production/products/{model}/parts";

    private static string? Name(JsonElement part) => part.GetProperty("name").GetString();

    private static JsonElement Find(IEnumerable<JsonElement> parts, Guid id) => parts.Single(part => part.GetProperty("id").GetGuid() == id);

    private static Guid IdOf(IEnumerable<JsonElement> parts, string name) =>
        parts.Single(part => Name(part) == name && part.GetProperty("isActive").GetBoolean()).GetProperty("id").GetGuid();

    private static async Task<Guid> NewModelAsync(HttpClient client) =>
        (await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله") })).Id;

    private static async Task<List<JsonElement>> PartsAsync(HttpClient client, Guid model)
    {
        var response = await client.GetAsync(PartsOf(model), Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Body()).EnumerateArray().ToList();
    }
}

internal static class PartApi
{
    /// <summary>Adds a part to a model and returns the model's parts; fails the test if it is refused.</summary>
    public static async Task<List<JsonElement>> AddPartAsync(this HttpClient client, Guid model, string name, string place, Guid? stageId = null)
    {
        var response = await client.PostAsJsonAsync($"/panel/production/products/{model}/parts", new { name, place, stageId }, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Body()).EnumerateArray().ToList();
    }
}
