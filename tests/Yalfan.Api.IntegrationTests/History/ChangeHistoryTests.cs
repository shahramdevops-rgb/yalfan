using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Catalog;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.History;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Parties.ContractorApi;
using static Yalfan.Api.IntegrationTests.Parties.WorkerApi;

namespace Yalfan.Api.IntegrationTests.History;

/// <summary>
/// The owner's change history of a model, a contractor and a worker (task 1.6.6, ADR 0027): one
/// block per save, newest first, names instead of ids, an IBAN with no number, and owner only.
/// The test clock stands still, so each change moves it on a second, as real saves would be.
/// </summary>
public sealed class ChangeHistoryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Products = "/panel/catalog/products";
    private const string History = "/panel/history";

    /// <summary>The account-number part of <see cref="ContractorApi.Iban"/>, which must appear nowhere.</summary>
    private const string IbanDigits = "0570029971601460641001";

    private static readonly string[] Small = ["کوچک"];

    [Fact]
    public async Task A_model_history_shows_each_save_newest_first_with_names_instead_of_ids()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var firstCategory = CatalogApi.UniqueName("کوله");
        var secondCategory = CatalogApi.UniqueName("کیف دستی");
        var name = CatalogApi.UniqueName("کیف");
        var (id, _) = await client.CreateProductAsync(new
        {
            name,
            categoryId = await client.CreateCategoryAsync(firstCategory),
            sizes = Small,
        });
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var newName = CatalogApi.UniqueName("کیف کمری");
        var category = await client.CreateCategoryAsync(secondCategory);

        await Step(client.PutAsJsonAsync($"{Products}/{id}", new { name = newName, categoryId = category }, Cancel));
        await Step(client.PostAsync($"{Products}/{id}/deactivate", null, Cancel));
        await Step(client.PostAsync($"{Products}/{id}/activate", null, Cancel));
        await Step(client.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "بزرگ" }, Cancel));
        var body = await client.AddOutsidePartAsync(id, "تنه");
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await Step(client.PostAsJsonAsync(
            "/panel/production/rates",
            new { productId = id, partId = body, amount = 1_200_000, startsOn = "2026-12-01" },
            Cancel));

        using var owner = await OwnerAsync();
        var response = await owner.GetAsync($"{History}/models/{id}", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync(Cancel);
        var page = await response.Body();
        Assert.Equal(JsonValueKind.Null, page.GetProperty("before").ValueKind);
        var saves = page.GetProperty("saves").EnumerateArray().ToList();
        Assert.Equal(7, saves.Count);
        Assert.All(saves, save => Assert.Equal("Test Operator", save.GetProperty("by").GetString()));
        Assert.True(saves.Select(save => save.GetProperty("at").GetDateTimeOffset()).SequenceEqual(
            saves.Select(save => save.GetProperty("at").GetDateTimeOffset()).OrderDescending()));

        // A rate reads under its part's name (ADR 0033), never the part's id.
        var rate = Assert.Single(Changes(saves[0]));
        Assert.Equal(new Head("rate", "created", "تنه"), HeadOf(rate));
        Assert.Equal([new Field("amount", null, "1200000"), new Field("startsOn", null, "2026-12-01")], Fields(rate));
        Assert.DoesNotContain(body.ToString(), text, StringComparison.OrdinalIgnoreCase);

        // A part names its kind of work by the stage's name, never by its id (ADR 0033).
        var part = Assert.Single(Changes(saves[1]));
        Assert.Equal(new Head("part", "created", "تنه"), HeadOf(part));
        Assert.Equal([new Field("name", null, "تنه"), new Field("place", null, "Outside"), new Field("stage", null, "دوخت")], Fields(part));

        var size = Assert.Single(Changes(saves[2]));
        Assert.Equal(new Head("size", "created", "بزرگ"), HeadOf(size));
        Assert.Equal([new Field("name", null, "بزرگ")], Fields(size));

        var off = Assert.Single(Changes(saves[4]));
        Assert.Equal(new Head("model", "updated", null), HeadOf(off));
        Assert.Equal([new Field("active", "true", "false")], Fields(off));

        var renamed = Assert.Single(Changes(saves[5]));
        Assert.Equal(new Head("model", "updated", null), HeadOf(renamed));
        // In the history's own order, not the audit's: name, description, category.
        Assert.Equal([new Field("name", name, newName), new Field("category", firstCategory, secondCategory)], Fields(renamed));

        // A new model comes with its three inside parts, in the same save (ADR 0033).
        var created = Changes(saves[6]);
        Assert.Equal(
            [
                new Head("model", "created", null),
                new Head("size", "created", "کوچک"),
                new Head("part", "created", "اتوکاری"),
                new Head("part", "created", "یراق‌آلات و نصب"),
                new Head("part", "created", "بسته‌بندی"),
            ],
            created.Select(HeadOf));
        Assert.Equal([new Field("name", null, "اتوکاری"), new Field("place", null, "Inside")], Fields(created[2]));
        Assert.Equal([new Field("name", null, name), new Field("category", null, firstCategory)], Fields(created[0]));

        Assert.DoesNotContain(category.ToString(), text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The bags of a fabric and colour went with task 2.12c, what the audit says of them did not (ADR 0082):
    /// a history from before then opens as any other, and says nothing of what it cannot name any more. A save
    /// that touched only a bag is no save of the model's either, so it takes no place on the page.
    /// </summary>
    [Fact]
    public async Task What_the_audit_still_says_of_a_models_old_bags_is_left_out_of_its_history()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var productId = id.ToString();
            var made = await db.AuditEntries.AsNoTracking().SingleAsync(e => e.EntityType == "products" && e.EntityId == productId, Cancel);
            var bagId = Guid.CreateVersion7().ToString();
            db.AuditEntries.Add(AuditEntry.Record(
                made.OccurredAt,
                made.UserId,
                made.TraceId,
                "product_variants",
                bagId,
                AuditAction.Created,
                $$"""{"sku": {"old": null, "new": "101-1"}, "productId": {"old": null, "new": "{{productId}}"} }"""));
            db.AuditEntries.Add(AuditEntry.Record(
                made.OccurredAt.AddSeconds(1),
                made.UserId,
                made.TraceId,
                "product_variants",
                bagId,
                AuditAction.Updated,
                """{"isActive": {"old": true, "new": false}}"""));
            await db.SaveChangesAsync(Cancel);
        }

        using var owner = await OwnerAsync();
        var response = await owner.GetAsync($"{History}/models/{id}", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var save = Assert.Single((await response.Body()).GetProperty("saves").EnumerateArray());
        Assert.Equal(["model", "part", "part", "part"], Changes(save).Select(change => change.GetProperty("part").GetString()));
    }

    [Fact]
    public async Task A_model_put_in_the_store_and_taken_out_shows_both_and_a_new_model_says_nothing_of_it()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        factory.Time.Advance(TimeSpan.FromSeconds(1));

        await Step(client.PostAsync($"{Products}/{id}/show-in-store", null, Cancel));
        await Step(client.PostAsync($"{Products}/{id}/hide-from-store", null, Cancel));

        using var owner = await OwnerAsync();
        var saves = (await (await owner.GetAsync($"{History}/models/{id}", Cancel)).Body()).GetProperty("saves").EnumerateArray().ToList();

        Assert.Equal(3, saves.Count);
        Assert.Equal([new Field("inStore", "true", "false")], Fields(Assert.Single(Changes(saves[0]))));
        Assert.Equal([new Field("inStore", "false", "true")], Fields(Assert.Single(Changes(saves[1]))));
        // Every new model is out of the store (ADR 0060), so its creation does not say so.
        Assert.DoesNotContain(Changes(saves[2]).SelectMany(Fields), field => field.Name == "inStore");
    }

    [Fact]
    public async Task A_models_price_is_told_when_it_is_typed_changed_and_removed_and_a_new_model_says_nothing_of_it()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        factory.Time.Advance(TimeSpan.FromSeconds(1));

        await Step(client.PutAsJsonAsync($"{Products}/{id}/price", new { amount = 38_000_000 }, Cancel));
        await Step(client.PutAsJsonAsync($"{Products}/{id}/price", new { amount = 41_500_000, shown = 38_000_000 }, Cancel));
        await Step(client.PutAsJsonAsync($"{Products}/{id}/price", new { shown = 41_500_000 }, Cancel));

        using var owner = await OwnerAsync();
        var saves = (await (await owner.GetAsync($"{History}/models/{id}", Cancel)).Body()).GetProperty("saves").EnumerateArray().ToList();

        // The amount alone: the currency, always Rial, is not the owner's to read (ADR 0027).
        Assert.Equal(4, saves.Count);
        Assert.Equal([new Field("price", "41500000", null)], Fields(Assert.Single(Changes(saves[0]))));
        Assert.Equal([new Field("price", "38000000", "41500000")], Fields(Assert.Single(Changes(saves[1]))));
        Assert.Equal([new Field("price", null, "38000000")], Fields(Assert.Single(Changes(saves[2]))));
        Assert.DoesNotContain(Changes(saves[3]).SelectMany(Fields), field => field.Name == "price");
    }

    [Fact]
    public async Task A_bags_measures_are_told_of_the_model_and_then_of_the_size_that_took_them()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        factory.Time.Advance(TimeSpan.FromSeconds(1));

        await Step(client.PutAsJsonAsync($"{Products}/{id}/measures", new { width = 40, strap = 110 }, Cancel));
        var added = await (await client.PostAsJsonAsync($"{Products}/{id}/sizes", new { name = "کوچک" }, Cancel)).Body();
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var size = added.GetProperty("sizes")[0].GetProperty("id").GetGuid();
        await Step(client.PutAsJsonAsync($"{Products}/{id}/sizes/{size}/measures", new { width = 42, strap = 110 }, Cancel));

        using var owner = await OwnerAsync();
        var saves = (await (await owner.GetAsync($"{History}/models/{id}", Cancel)).Body()).GetProperty("saves").EnumerateArray().ToList();

        // Only what changed, and only what is known: a new model's empty measures say nothing.
        Assert.Equal(4, saves.Count);
        Assert.Equal([new Field("width", "40", "42")], Fields(Assert.Single(Changes(saves[0]))));
        Assert.Equal(
            [new Field("strap", null, "110"), new Field("width", null, "40")],
            Fields(Assert.Single(Changes(saves[2]))).OrderBy(field => field.Name, StringComparer.Ordinal));
        Assert.DoesNotContain(Changes(saves[3]).SelectMany(Fields), field => field.Name is "width" or "height" or "depth" or "strap");

        // The model's go to its first size in one save, so the owner reads where they went.
        var moved = Changes(saves[1]).SelectMany(Fields).ToList();
        Assert.Contains(new Field("width", "40", null), moved);
        Assert.Contains(new Field("width", null, "40"), moved);
    }

    [Fact]
    public async Task A_text_in_another_language_is_told_as_a_change_of_its_model_or_size_when_typed_changed_and_taken_off()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کوله"), sizes = Small });
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var size = (await (await client.GetAsync($"{Products}/{id}", Cancel)).Body()).GetProperty("sizes")[0].GetProperty("id").GetGuid();
        var (first, second) = (CatalogApi.UniqueName("City Backpack"), CatalogApi.UniqueName("Town Backpack"));

        await Step(client.PutAsJsonAsync($"{Products}/{id}/translations/en", new { name = first, sizes = new[] { new { id = size, name = "Small" } } }, Cancel));
        await Step(client.PutAsJsonAsync($"{Products}/{id}/translations/en", new { name = second, description = "Light." }, Cancel));
        await Step(client.PutAsJsonAsync($"{Products}/{id}/translations/ar", new { name = "حقيبة ظهر", description = "خفيفة" }, Cancel));
        await Step(client.PutAsJsonAsync($"{Products}/{id}/translations/en", new { sizes = new[] { new { id = size, name = "" } } }, Cancel));

        using var owner = await OwnerAsync();
        var saves = (await (await owner.GetAsync($"{History}/models/{id}", Cancel)).Body()).GetProperty("saves").EnumerateArray().ToList();
        Assert.Equal(5, saves.Count);

        // Taken off: the model and its size are still there, so neither was deleted.
        var off = Changes(saves[0]);
        Assert.Equal([new Head("model", "updated", null), new Head("size", "updated", "کوچک")], off.Select(HeadOf));
        Assert.Equal([new Field("englishName", second, null), new Field("englishDescription", "Light.", null)], Fields(off[0]));
        Assert.Equal([new Field("englishName", "Small", null)], Fields(off[1]));

        var arabic = Assert.Single(Changes(saves[1]));
        Assert.Equal([new Field("arabicName", null, "حقيبة ظهر"), new Field("arabicDescription", null, "خفيفة")], Fields(arabic));

        Assert.Equal(
            [new Field("englishName", first, second), new Field("englishDescription", null, "Light.")],
            Fields(Assert.Single(Changes(saves[2]))));

        // Typed for the first time: a row of its own, and still a change of the model; no description, none told.
        var typed = Changes(saves[3]);
        Assert.Equal([new Head("model", "updated", null), new Head("size", "updated", "کوچک")], typed.Select(HeadOf));
        Assert.Equal([new Field("englishName", null, first)], Fields(typed[0]));
        Assert.Equal([new Field("englishName", null, "Small")], Fields(typed[1]));

        Assert.Equal("created", HeadOf(Changes(saves[4])[0]).Action);
    }

    [Fact]
    public async Task A_contractor_history_shows_his_stages_and_the_iban_only_as_set_replaced_or_removed()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var sewing = await client.SeededStageAsync("دوخت");
        var packing = await client.SeededStageAsync("بسته‌بندی");
        var contractor = await client.CreateContractorAsync(iban: OtherIban, stageIds: [sewing]);
        var id = contractor.Id();
        var mobile = contractor.GetProperty("mobileNumber").GetString();
        var fullName = contractor.GetProperty("fullName").GetString();
        factory.Time.Advance(TimeSpan.FromSeconds(1));

        await Step(client.PutAsJsonAsync(
            $"{Contractors}/{id}", new { fullName, mobileNumber = mobile, stageIds = new[] { packing } }, Cancel));
        await Step(client.PutAsJsonAsync($"{Contractors}/{id}/iban", new { iban = Iban }, Cancel));
        await Step(client.DeleteAsync($"{Contractors}/{id}/iban", Cancel));
        await Step(client.PutAsJsonAsync($"{Contractors}/{id}/iban", new { iban = Iban }, Cancel));

        using var owner = await OwnerAsync();
        var response = await owner.GetAsync($"{History}/contractors/{id}", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saves = (await response.Body()).GetProperty("saves").EnumerateArray().ToList();
        Assert.Equal(5, saves.Count);
        Assert.Equal([new Field("iban", "false", "true")], Fields(Assert.Single(Changes(saves[0]))));
        Assert.Equal([new Field("iban", "true", "false")], Fields(Assert.Single(Changes(saves[1]))));
        Assert.Equal([new Field("iban", "true", "true")], Fields(Assert.Single(Changes(saves[2]))));

        // In the order of the work: sewing before packing.
        Assert.Equal([new Head("stage", "deleted", "دوخت"), new Head("stage", "created", "بسته‌بندی")], Changes(saves[3]).Select(HeadOf));

        var created = Changes(saves[4]);
        Assert.Equal([new Head("contractor", "created", null), new Head("stage", "created", "دوخت")], created.Select(HeadOf));
        Assert.Equal(
            [new Field("fullName", null, fullName), new Field("mobileNumber", null, mobile), new Field("iban", null, "true")],
            Fields(created[0]));

        Assert.DoesNotContain(IbanDigits[^8..], await response.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_worker_history_shows_a_new_start_date_and_a_worker_added_without_an_iban_has_none()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var worker = await client.CreateWorkerAsync();
        var id = worker.GetProperty("id").GetGuid();
        factory.Time.Advance(TimeSpan.FromSeconds(1));

        await Step(client.PutAsJsonAsync(
            $"{Workers}/{id}",
            new
            {
                fullName = worker.GetProperty("fullName").GetString(),
                mobileNumber = worker.GetProperty("mobileNumber").GetString(),
                stageIds = new[] { await client.SeededStageAsync("برش") },
                startDate = "2019-09-23",
            },
            Cancel));

        using var owner = await OwnerAsync();
        var saves = (await (await owner.GetAsync($"{History}/workers/{id}", Cancel)).Body()).GetProperty("saves").EnumerateArray().ToList();

        Assert.Equal(2, saves.Count);
        Assert.Equal([new Field("startDate", StartDate, "2019-09-23")], Fields(Assert.Single(Changes(saves[0]))));
        var created = Changes(saves[1]);
        Assert.Equal([new Head("worker", "created", null), new Head("stage", "created", "برش")], created.Select(HeadOf));
        Assert.DoesNotContain(Fields(created[0]), field => field.Name is "iban" or "active" or "notes");
        Assert.Contains(new Field("startDate", null, StartDate), Fields(created[0]));
    }

    [Fact]
    public async Task A_long_history_is_read_twenty_saves_at_a_time()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        for (var change = 0; change < 24; change++)
        {
            await Step(client.PostAsync($"{Products}/{id}/{(change % 2 == 0 ? "deactivate" : "activate")}", null, Cancel));
        }

        using var owner = await OwnerAsync();
        var first = await (await owner.GetAsync($"{History}/models/{id}", Cancel)).Body();
        var before = first.GetProperty("before").GetString();
        var second = await (await owner.GetAsync($"{History}/models/{id}?before={Uri.EscapeDataString(before!)}", Cancel)).Body();

        var firstSaves = first.GetProperty("saves").EnumerateArray().Select(save => save.GetProperty("at").GetDateTimeOffset()).ToList();
        var secondSaves = second.GetProperty("saves").EnumerateArray().Select(save => save.GetProperty("at").GetDateTimeOffset()).ToList();
        Assert.Equal(20, firstSaves.Count);
        Assert.Equal(5, secondSaves.Count);
        Assert.True(firstSaves.Min() > secondSaves.Max());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("before").ValueKind);
        Assert.Equal("created", Changes(second.GetProperty("saves").EnumerateArray().Last())[0].GetProperty("action").GetString());
    }

    [Fact]
    public async Task A_bag_of_the_store_and_its_photos_are_told_by_its_number_and_its_fabric_by_name()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var suede = CatalogApi.UniqueName("جیر");
        var fabric = await client.CreateFabricAsync(suede);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var (bag, photo) = await client.NewBagAsync(id);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await Step(client.PutAsJsonAsync($"/panel/catalog/products/{id}/patterns/{bag}/fabric", new { fabricId = fabric }, Cancel));
        await Step(client.DeleteAsync($"/panel/catalog/products/{id}/photos/{photo}", Cancel));

        using var owner = await OwnerAsync();
        var saves = (await (await owner.GetAsync($"{History}/models/{id}", Cancel)).Body()).GetProperty("saves").EnumerateArray().ToList();

        var removed = Assert.Single(Changes(saves[0]));
        Assert.Equal(new Head("photo", "updated", "1"), HeadOf(removed));
        Assert.Equal("removed", Assert.Single(Fields(removed)).Name);

        var fabricSet = Assert.Single(Changes(saves[1]));
        Assert.Equal(new Head("pattern", "updated", "1"), HeadOf(fabricSet));
        Assert.Equal(new Field("fabric", null, suede), Assert.Single(Fields(fabricSet)));

        // The bag and its first photo, made together, the bag first.
        var made = Changes(saves[2]);
        Assert.Equal([new Head("pattern", "created", "1"), new Head("photo", "created", "1")], made.Select(HeadOf));
        Assert.Empty(Fields(made[1]));
    }

    [Fact]
    public async Task A_bags_prints_are_told_by_name_as_they_come_and_go_and_never_as_the_bag_made_or_deleted()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (kilim, leopard) = (CatalogApi.UniqueName("گلیم"), CatalogApi.UniqueName("پلنگی"));
        var ids = new[] { await client.CreatePrintAsync(kilim), await client.CreatePrintAsync(leopard) };
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var (bag, _) = await client.NewBagAsync(id);
        var prints = $"/panel/catalog/products/{id}/patterns/{bag}/prints";
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await Step(client.PutAsJsonAsync(prints, new { printIds = ids[..1] }, Cancel));

        // The same print sent again, a retry: nothing changed, so no save is told.
        await Step(client.PutAsJsonAsync(prints, new { printIds = ids[..1] }, Cancel));
        await Step(client.PutAsJsonAsync(prints, new { printIds = ids }, Cancel));
        await Step(client.PutAsJsonAsync(prints, new { printIds = ids[1..] }, Cancel));

        using var owner = await OwnerAsync();
        var saves = (await (await owner.GetAsync($"{History}/models/{id}", Cancel)).Body()).GetProperty("saves").EnumerateArray().ToList();

        var changes = saves.Take(3).Select(save => Assert.Single(Changes(save))).ToList();
        Assert.All(changes, change => Assert.Equal(new Head("pattern", "updated", "1"), HeadOf(change)));
        Assert.Equal(
            [new Field("print", kilim, null), new Field("print", null, leopard), new Field("print", null, kilim)],
            changes.Select(change => Assert.Single(Fields(change))));
        Assert.Equal(new Head("pattern", "created", "1"), HeadOf(Changes(saves[3])[0]));
    }

    [Fact]
    public async Task A_bag_sold_out_and_sold_again_is_told_by_its_number_and_a_new_bag_says_nothing_of_it()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        var (bag, _) = await client.NewBagAsync(id);
        var address = $"/panel/catalog/products/{id}/patterns/{bag}";
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await Step(client.PostAsync($"{address}/mark-sold-out", null, Cancel));

        // Said again, a retry: nothing changed, so no save is told.
        await Step(client.PostAsync($"{address}/mark-sold-out", null, Cancel));
        await Step(client.PostAsync($"{address}/mark-available", null, Cancel));

        using var owner = await OwnerAsync();
        var saves = (await (await owner.GetAsync($"{History}/models/{id}", Cancel)).Body()).GetProperty("saves").EnumerateArray().ToList();

        var changes = saves.Take(2).Select(save => Assert.Single(Changes(save))).ToList();
        Assert.All(changes, change => Assert.Equal(new Head("pattern", "updated", "1"), HeadOf(change)));
        Assert.Equal(
            [new Field("soldOut", "true", "false"), new Field("soldOut", "false", "true")],
            changes.Select(change => Assert.Single(Fields(change))));
        var made = Changes(saves[2])[0];
        Assert.Equal(new Head("pattern", "created", "1"), HeadOf(made));
        Assert.Empty(Fields(made));
    }

    [Fact]
    public async Task A_bags_colours_put_right_are_told_by_their_codes_and_the_guess_again_by_nothing()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (id, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        var (bag, _) = await client.NewBagAsync(id);
        var colours = $"/panel/catalog/products/{id}/patterns/{bag}/colours";
        var guessed = (await (await client.GetAsync($"/panel/catalog/products/{id}/patterns", Cancel)).Body())
            .EnumerateArray().Single().GetProperty("colours").EnumerateArray().Select(colour => colour.GetString()!).ToArray();
        string[] navyAndPink = ["navy", "pink"];
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await Step(client.PutAsJsonAsync(colours, new { colours = navyAndPink }, Cancel));

        // The same colours sent again, a retry: nothing changed, so no save is told.
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await Step(client.PutAsJsonAsync(colours, new { colours = navyAndPink }, Cancel));
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await Step(client.PutAsJsonAsync(colours, new { colours = Array.Empty<string>() }, Cancel));
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await Step(client.PutAsJsonAsync(colours, new { colours = guessed }, Cancel));

        using var owner = await OwnerAsync();
        var saves = (await (await owner.GetAsync($"{History}/models/{id}", Cancel)).Body()).GetProperty("saves").EnumerateArray().ToList();

        var changes = saves.Take(3).Select(save => Assert.Single(Changes(save))).ToList();
        Assert.All(changes, change => Assert.Equal(new Head("pattern", "updated", "1"), HeadOf(change)));
        Assert.Equal(
            [new Field("colours", "", null), new Field("colours", "Navy,Pink", ""), new Field("colours", null, "Navy,Pink")],
            changes.Select(change => Assert.Single(Fields(change))));
    }

    [Theory]
    [InlineData(Role.Manager)]
    [InlineData(Role.Operator)]
    public async Task Only_the_owner_reads_a_history(Role role)
    {
        using var client = await factory.CreateClientAsAsync(role);
        var (model, _) = await client.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        var contractor = (await client.CreateContractorAsync()).Id();
        var worker = (await client.CreateWorkerAsync()).GetProperty("id").GetGuid();

        foreach (var path in new[] { $"models/{model}", $"contractors/{contractor}", $"workers/{worker}" })
        {
            var response = await client.GetAsync($"{History}/{path}", Cancel);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("models", "catalog.product_not_found")]
    [InlineData("contractors", "parties.contractor_not_found")]
    [InlineData("workers", "parties.worker_not_found")]
    public async Task The_history_of_a_record_that_does_not_exist_is_not_found(string kind, string code)
    {
        using var owner = await OwnerAsync();

        var response = await owner.GetAsync($"{History}/{kind}/{Guid.NewGuid()}", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(code, await response.ErrorCode());
    }

    [Fact]
    public async Task Every_field_the_audit_records_for_a_history_is_known_to_it()
    {
        // A created row records every field it has, so creating one of each kind shows them all.
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var fabric = await client.CreateFabricAsync();
        var (product, _) = await client.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            description = "دو جیب",
            categoryId = await client.CreateCategoryAsync(),
            sizes = Small,
        });
        var (bag, _) = await client.NewBagAsync(product);
        await client.PutAsJsonAsync($"/panel/catalog/products/{product}/patterns/{bag}/fabric", new { fabricId = fabric }, Cancel);
        await client.PutAsJsonAsync($"/panel/catalog/products/{product}/patterns/{bag}/prints", new { printIds = new[] { await client.CreatePrintAsync() } }, Cancel);
        await client.PutAsJsonAsync($"/panel/catalog/products/{product}/price", new { amount = 38_000_000 }, Cancel);
        await client.AddRateAsync(product, await client.AddOutsidePartAsync(product, "تنه"), 10_000, "2026-01-01");
        await client.CreateContractorAsync(iban: Iban);
        await client.CreateWorkerAsync(iban: Iban);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tables = HistoryVocabulary.Tables.Keys.ToList();
        var entries = await db.AuditEntries.AsNoTracking()
            .Where(entry => tables.Contains(entry.EntityType) && entry.Action == AuditAction.Created)
            .ToListAsync(Cancel);

        Assert.Equal(tables.Order(StringComparer.Ordinal), entries.Select(entry => entry.EntityType).Distinct().Order(StringComparer.Ordinal));
        foreach (var entry in entries)
        {
            using var changes = JsonDocument.Parse(entry.Changes);
            var known = HistoryVocabulary.Tables[entry.EntityType].Fields;
            Assert.All(changes.RootElement.EnumerateObject(), field => Assert.True(
                known.ContainsKey(field.Name),
                $"{entry.EntityType}.{field.Name} is recorded by the audit but not named in HistoryVocabulary."));
        }
    }

    /// <summary>Sends one change and moves the clock on, so the next change is a save of its own.</summary>
    private async Task Step(Task<HttpResponseMessage> change)
    {
        using var response = await change;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
    }

    /// <summary>An owner account of its own, as the configuration would add one (ADR 0026).</summary>
    private async Task<HttpClient> OwnerAsync()
    {
        var mobile = ApiFactory.NextMobile();
        await factory.CreateOwnerAccountAsync(mobile);
        var client = factory.CreateBrowserClient();
        await factory.LoginAsync(client, mobile);
        return client;
    }

    private static List<JsonElement> Changes(JsonElement save) => save.GetProperty("changes").EnumerateArray().ToList();

    private static Head HeadOf(JsonElement change) =>
        new(change.GetProperty("part").GetString(), change.GetProperty("action").GetString(), change.GetProperty("label").GetString());

    private static List<Field> Fields(JsonElement change) =>
        change.GetProperty("fields").EnumerateArray()
            .Select(field => new Field(field.GetProperty("name").GetString(), field.GetProperty("old").GetString(), field.GetProperty("new").GetString()))
            .ToList();

    /// <summary>What a change is about: its part, its action and its label.</summary>
    private sealed record Head(string? Part, string? Action, string? Label);

    private sealed record Field(string? Name, string? Old, string? New);
}
