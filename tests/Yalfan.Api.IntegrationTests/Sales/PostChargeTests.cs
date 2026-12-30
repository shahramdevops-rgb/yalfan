using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Store;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Sales;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Sales;

/// <summary>
/// What the post costs a buyer, written in the panel and said by the store on its Persian pages (task 12.2, ADR 0100). One row
/// in one database, so each test reads what it is before it changes it.
/// </summary>
public sealed class PostChargeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Post = $"{StorePageApi.Page}/post";

    [Fact]
    public async Task It_starts_as_the_workshop_said()
    {
        await using var fresh = new ApiFactory();
        await fresh.InitializeAsync();
        using var visitor = fresh.CreateClient();

        var post = (await (await visitor.GetAsync("/store/fa/catalog", Cancel)).Body()).GetProperty("post");

        Assert.Equal((2_000_000, 60_000_000), (post.GetProperty("price").GetInt64(), post.GetProperty("freeFrom").GetInt64()));
    }

    [Fact]
    public async Task Every_staff_role_sets_it_and_the_store_says_it_on_its_persian_pages_alone()
    {
        foreach (var (role, price, freeFrom) in new (Role, long, long?)[]
        {
            (Role.Operator, 2_500_000, 70_000_000), (Role.Manager, 3_000_000, null), (Role.Owner, 2_000_000, 60_000_000),
        })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            var saved = await staff.PutAsJsonAsync(Post, new { price, freeFrom, revision = await RevisionAsync(staff) }, Cancel);

            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            Assert.Equal(price, (await saved.Body()).GetProperty("post").GetProperty("price").GetInt64());

            var shown = await ShownAsync("fa");
            Assert.Equal(price, shown.GetProperty("price").GetInt64());
            Assert.Equal(freeFrom, shown.GetProperty("freeFrom") is { ValueKind: JsonValueKind.Number } from ? from.GetInt64() : null);
            Assert.Equal(JsonValueKind.Null, (await ShownAsync("ar")).ValueKind);
            Assert.Equal(JsonValueKind.Null, (await ShownAsync("en")).ValueKind);
        }
    }

    [Fact]
    public async Task An_amount_that_cannot_be_is_refused_at_its_field()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var revision = await RevisionAsync(office);

        foreach (var (price, freeFrom, field, code) in new (long?, long?, string, string)[]
        {
            (null, 60_000_000, "price", "validation.required"),
            (0, 60_000_000, "price", "sales.post_charge_not_positive"),
            (PostCharge.MaxAmount + 1, null, "price", "sales.post_charge_too_large"),
            (2_000_000, 0, "freeFrom", "sales.post_charge_not_positive"),
            (2_000_000, PostCharge.MaxAmount + 1, "freeFrom", "sales.post_charge_too_large"),
        })
        {
            var refused = await office.PutAsJsonAsync(Post, new { price, freeFrom, revision }, Cancel);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(code, await refused.FieldCodeAsync(field));
        }

        Assert.Equal(revision, await RevisionAsync(office));
    }

    [Fact]
    public async Task A_save_from_a_page_that_showed_other_amounts_is_refused_at_any_moment()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var stale = await RevisionAsync(office);
        await office.PutAsJsonAsync(Post, new { price = 2_100_000, freeFrom = (long?)null, revision = stale }, Cancel);
        var late = await office.PutAsJsonAsync(Post, new { price = 2_200_000, freeFrom = (long?)null, revision = stale }, Cancel);
        Assert.Equal((HttpStatusCode.Conflict, "sales.post_charge_changed"), (late.StatusCode, await late.ErrorCode()));

        var moment = new CommandMoment();
        await using var watched = moment.Watch(factory);
        using var second = watched.CreateClient();
        second.DefaultRequestHeaders.Authorization = office.DefaultRequestHeaders.Authorization;
        var refusals = 0;
        for (var before = 1; ; before++)
        {
            var revision = await RevisionAsync(office);
            moment.Before(before, async () =>
                await office.PutAsJsonAsync(Post, new { price = 3_000_000 + before, freeFrom = (long?)null, revision }, Cancel));
            var saved = await second.PutAsJsonAsync(Post, new { price = 4_000_000 + before, freeFrom = (long?)null, revision }, Cancel);
            if (moment.Command is null)
            {
                break;
            }

            if (saved.StatusCode != HttpStatusCode.OK)
            {
                refusals++;
                Assert.Equal((HttpStatusCode.Conflict, "sales.post_charge_changed"), (saved.StatusCode, await saved.ErrorCode()));
                Assert.Equal(3_000_000 + before, (await ShownAsync("fa")).GetProperty("price").GetInt64());
            }
        }

        Assert.True(refusals > 0);
    }

    [Fact]
    public async Task Only_staff_change_it_and_each_change_is_audited()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        using var contractor = await factory.NewAppContractorAsync(office);
        using var visitor = factory.CreateClient();
        var (buyer, _) = await factory.NewCustomerAsync();
        var revision = await RevisionAsync(office);
        var body = new { price = 1_234_567, freeFrom = 60_000_000, revision };

        Assert.Equal(HttpStatusCode.Forbidden, (await contractor.App.PutAsJsonAsync(Post, body, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PutAsJsonAsync(Post, body, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await buyer.PutAsJsonAsync(Post, body, Cancel)).StatusCode);
        Assert.Equal(revision, await RevisionAsync(office));

        await office.PutAsJsonAsync(Post, body, Cancel);

        await using var scope = factory.Services.CreateAsyncScope();
        var last = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.AsNoTracking()
            .Where(entry => entry.EntityType == "post_charges").OrderByDescending(entry => entry.Id).FirstAsync(Cancel);
        Assert.Equal((AuditAction.Updated, AuditActor.User), (last.Action, last.Actor));
        Assert.Equal(1_234_567, JsonDocument.Parse(last.Changes).RootElement.GetProperty("price").GetProperty("new").GetInt64());
    }

    private static async Task<int> RevisionAsync(HttpClient office) =>
        (await (await office.GetAsync(StorePageApi.Page, Cancel)).Body()).GetProperty("post").GetProperty("revision").GetInt32();

    private async Task<JsonElement> ShownAsync(string locale)
    {
        using var visitor = factory.CreateClient();
        return (await (await visitor.GetAsync($"/store/{locale}/catalog", Cancel)).Body()).GetProperty("post");
    }
}
