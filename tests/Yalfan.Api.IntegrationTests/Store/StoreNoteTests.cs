using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Store;

/// <summary>
/// The workshop's texts on every bag's page (task 11.5e, ADR 0095): there from the first day, written over in the panel
/// in three languages together, and shown by the store. The tests of a class share one database and so one text of each:
/// each writes the one it reads.
/// </summary>
public sealed class StoreNoteTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Notes = $"{StorePageApi.Page}/notes";

    private readonly HttpClient _visitor = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task Each_text_is_there_from_the_first_day_in_its_languages_as_the_panel_would_have_saved_it()
    {
        // A database no other test writes in.
        await using var fresh = new ApiFactory();
        await fresh.InitializeAsync();
        await using var scope = fresh.Services.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().StoreNotes.AsNoTracking().ToListAsync(Cancel);

        Assert.Equal(9, rows.Count);
        Assert.Equal(Enum.GetValues<StoreNoteKind>(), rows.Select(row => row.Kind).Distinct().Order());
        Assert.All(rows, row => Assert.Equal(row.Text, StoreNote.Checked(row.Text, row.Locale).Value));
    }

    [Fact]
    public async Task A_text_written_in_the_panel_is_the_stores_in_its_language_or_in_persian_or_not_at_all()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);

        var saved = await office.PutAsJsonAsync($"{Notes}/care", new { fa = "  دستی بشویید.\nدر سایه. ", ar = "", en = "Wash by hand." }, Cancel);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var care = (await saved.Body()).GetProperty("notes").GetProperty("care");
        Assert.Equal("دستی بشویید.\nدر سایه.", care.GetProperty("fa").GetString());
        Assert.Equal(JsonValueKind.Null, care.GetProperty("ar").ValueKind);
        Assert.Equal("Wash by hand.", care.GetProperty("en").GetString());

        Assert.Equal(("دستی بشویید.\nدر سایه.", "fa"), await ShownAsync("fa", "care"));
        Assert.Equal(("Wash by hand.", "en"), await ShownAsync("en", "care"));
        // Not written in Arabic: the Persian, said to be Persian.
        Assert.Equal(("دستی بشویید.\nدر سایه.", "fa"), await ShownAsync("ar", "care"));

        // A language not sent keeps what it has: another may have written it while the page was open.
        await office.PutAsJsonAsync($"{Notes}/care", new { ar = "اغسلها يدويًا." }, Cancel);
        Assert.Equal(("اغسلها يدويًا.", "ar"), await ShownAsync("ar", "care"));
        Assert.Equal(("Wash by hand.", "en"), await ShownAsync("en", "care"));

        // Without the Persian, a text stands in its own language alone.
        await office.PutAsJsonAsync($"{Notes}/care", new { fa = "", ar = "" }, Cancel);
        Assert.Equal(("Wash by hand.", "en"), await ShownAsync("en", "care"));
        Assert.Null(await ShownAsync("fa", "care"));
        Assert.Null(await ShownAsync("ar", "care"));

        await office.PutAsJsonAsync($"{Notes}/care", new { en = " " }, Cancel);
        Assert.Null(await ShownAsync("en", "care"));
    }

    [Fact]
    public async Task A_text_that_cannot_stand_is_refused_at_its_box_and_the_others_with_it()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        await office.PutAsJsonAsync($"{Notes}/returns", new { fa = "پس می‌گیریم.", en = "We take it back." }, Cancel);
        var tooLong = new string('1', StoreNote.TextMaxLength + 1);

        foreach (var (box, code, body) in new (string, string, object)[]
        {
            ("fa", "catalog.description_too_long", new { fa = tooLong, en = "Changed." }),
            ("ar", "catalog.description_too_long", new { fa = "عوض شد.", ar = tooLong }),
            ("en", "catalog.description_too_long", new { fa = "عوض شد.", en = tooLong }),
            ("en", "catalog.text_not_english", new { fa = "عوض شد.", en = "پس می‌گیریم." }),
        })
        {
            var refused = await office.PutAsJsonAsync($"{Notes}/returns", body, Cancel);

            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(code, await refused.FieldCodeAsync(box));
        }

        Assert.Equal(("پس می‌گیریم.", "fa"), await ShownAsync("fa", "returns"));
        Assert.Equal(("We take it back.", "en"), await ShownAsync("en", "returns"));

        // Not one of the three.
        Assert.Equal(HttpStatusCode.NotFound, (await office.PutAsJsonAsync($"{Notes}/privacy", new { fa = "متن" }, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await office.PutAsJsonAsync($"{Notes}/0", new { fa = "متن" }, Cancel)).StatusCode);
    }

    [Theory]
    [InlineData("", "By post.", "By Tipax.")] // Both write the first English one.
    [InlineData("By hand.", "", "By Tipax.")] // One takes off what the other changes.
    [InlineData("By hand.", "", "")] // Both take it off.
    public async Task Two_saves_of_one_text_at_once_end_in_one_of_them_or_a_refusal_that_says_so(string before, string others, string mine)
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var moment = new CommandMoment();
        await using var watched = moment.Watch(factory);
        using var second = watched.CreateClient();
        second.DefaultRequestHeaders.Authorization = office.DefaultRequestHeaders.Authorization;

        // Another's save comes in before each command of the request in turn, until it sends no more.
        var answers = new List<string?>();
        do
        {
            await WriteAsync(before);
            moment.Before(answers.Count + 1, () => WriteAsync(others));
            var response = await second.PutAsJsonAsync($"{Notes}/care", new { en = mine }, Cancel);

            answers.Add(response.IsSuccessStatusCode ? null : await response.ErrorCode());
            if (!response.IsSuccessStatusCode)
            {
                // Refused, so what the other wrote stands.
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
                Assert.Equal(others.Length == 0 ? "fa" : "en", (await ShownAsync("en", "care"))?.Lang);
            }
        }
        while (moment.Command is not null);

        Assert.Contains("catalog.store_note_changed", answers);
        Assert.All(answers, answer => Assert.True(answer is null or "catalog.store_note_changed", answer));

        async Task WriteAsync(string en) =>
            Assert.Equal(HttpStatusCode.OK, (await office.PutAsJsonAsync($"{Notes}/care", new { fa = "دستی.", en }, Cancel)).StatusCode);
    }

    [Fact]
    public async Task Only_staff_write_them_and_each_change_is_audited()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        await office.PutAsJsonAsync($"{Notes}/delivery", new { fa = "با پست.", ar = "بالبريد.", en = "" }, Cancel);
        var before = await AuditAsync();

        using var contractor = await factory.NewAppContractorAsync(office);
        foreach (var (client, status) in new[] { (contractor.App, HttpStatusCode.Forbidden), (_visitor, HttpStatusCode.Unauthorized) })
        {
            Assert.Equal(status, (await client.PutAsJsonAsync($"{Notes}/delivery", new { fa = "رایگان." }, Cancel)).StatusCode);
        }

        // The Persian changed, the Arabic as it was, an English one written: two entries, not three.
        await office.PutAsJsonAsync($"{Notes}/delivery", new { fa = "با تیپاکس.", ar = "بالبريد.", en = "By Tipax." }, Cancel);

        Assert.Equal(("با تیپاکس.", "fa"), await ShownAsync("fa", "delivery"));
        var after = (await AuditAsync())[before.Count..];
        Assert.Equal(
            [("Delivery,en", AuditAction.Created), ("Delivery,fa", AuditAction.Updated)],
            after.Select(entry => (entry.EntityId, entry.Action)).Order());
        Assert.All(after, entry => Assert.NotNull(entry.UserId));
        var changes = JsonDocument.Parse(after.Single(entry => entry.EntityId == "Delivery,fa").Changes).RootElement.GetProperty("text");
        Assert.Equal(("با پست.", "با تیپاکس."), (changes.GetProperty("old").GetString(), changes.GetProperty("new").GetString()));
    }

    private async Task<List<AuditEntry>> AuditAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.AsNoTracking()
            .Where(entry => entry.EntityType == "store_notes" && entry.EntityId.StartsWith("Delivery"))
            .OrderBy(entry => entry.Id)
            .ToListAsync(Cancel);
    }

    /// <summary>A text as a visitor is answered it, with the language it is in, or null.</summary>
    private async Task<(string? Text, string? Lang)?> ShownAsync(string locale, string note)
    {
        var response = await _visitor.GetAsync($"/store/{locale}/catalog", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var shown = (await response.Body()).GetProperty("notes").GetProperty(note);
        return shown.ValueKind == JsonValueKind.Null
            ? null
            : (shown.GetProperty("text").GetString(), shown.GetProperty("lang").GetString());
    }
}
