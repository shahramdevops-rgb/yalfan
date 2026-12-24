using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.History;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Notifications;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>
/// The owner's SMS page (ADR 0055): a switch per group of messages, turned only by the owner and
/// each turn in the audit, a group switched off queuing nothing; and the messages sent, the newest
/// first, with their words, whose number they went to and whether they arrived, never a login
/// code. Every test that turns a group off turns it on again, since the class shares a database.
/// </summary>
public sealed class SmsPageTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Groups = "/panel/sms/groups";
    private const string Messages = "/panel/sms/messages";

    private static readonly Dictionary<string, string> Payment = new() { ["amount"] = "18000000" };

    private static readonly Dictionary<string, string> Issued = new() { ["number"] = "123", ["pieces"] = "60", ["dueOn"] = "2026-12-16" };

    [Fact]
    public async Task Every_group_has_its_switch_and_starts_on()
    {
        using var owner = await OwnerAsync();

        var groups = (await (await owner.GetAsync(Groups, Cancel)).Body()).EnumerateArray().ToList();

        Assert.Equal(SmsGroups.All.Select(group => group.Key), groups.Select(group => group.GetProperty("group").GetString()));
        Assert.All(groups, group => Assert.True(group.GetProperty("isOn").GetBoolean()));
        Assert.Equal(
            [SmsKinds.Payment, SmsKinds.Advance, SmsKinds.Deduction, SmsKinds.Credit, SmsKinds.EntryReversed],
            groups[1].GetProperty("kinds").EnumerateArray().Select(kind => kind.GetString()));

        // A row in the database for each, as the migration made them: the queue reads them.
        await using var scope = factory.Services.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().SmsSwitches.AsNoTracking()
            .Select(row => row.Group).ToListAsync(Cancel);
        Assert.Equal(SmsGroups.All.Select(group => group.Key).Order(), rows.Order());
    }

    [Theory]
    [InlineData(Role.Manager)]
    [InlineData(Role.Operator)]
    public async Task Only_the_owner_reaches_the_sms_page(Role role)
    {
        using var client = await factory.CreateClientAsAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Groups, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"{Groups}/{SmsGroups.ContractorMoney}/off", null, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"{Groups}/{SmsGroups.ContractorMoney}/on", null, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Messages, Cancel)).StatusCode);
        Assert.True(await IsOnAsync(SmsGroups.ContractorMoney));
    }

    [Fact]
    public async Task Nobody_logged_out_reaches_it()
    {
        using var client = factory.CreateBrowserClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Groups, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync($"{Groups}/{SmsGroups.Late}/off", null, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Messages, Cancel)).StatusCode);
    }

    [Fact]
    public async Task A_group_switched_off_queues_none_of_its_messages_and_the_others_still_go()
    {
        using var owner = await OwnerAsync();
        var mobile = ApiFactory.NextMobile();

        await TurnAsync(owner, SmsGroups.ContractorMoney, on: false);
        try
        {
            Assert.False(await QueueAsync(mobile, SmsKinds.Payment, Payment));
            Assert.False(await QueueAsync(mobile, SmsKinds.EntryReversed, new() { ["entry"] = SmsKinds.Payment, ["amount"] = "1000" }));
            Assert.True(await QueueAsync(mobile, SmsKinds.WorkOrderIssued, Issued));
            await factory.RunSmsRoundAsync();

            Assert.Equal([SmsKinds.WorkOrderIssued], await KindsSentToAsync(mobile));
            Assert.Equal([SmsKinds.WorkOrderIssued], factory.Sms.SentTo(mobile).Select(message => message.Kind));
        }
        finally
        {
            await TurnAsync(owner, SmsGroups.ContractorMoney, on: true);
        }

        Assert.True(await QueueAsync(mobile, SmsKinds.Payment, Payment));
        Assert.Contains(SmsKinds.Payment, await KindsSentToAsync(mobile));
    }

    [Fact]
    public async Task A_message_queued_before_its_group_is_switched_off_still_goes()
    {
        // Its event happened while the group was on, so what it says is true and was allowed.
        using var owner = await OwnerAsync();
        var mobile = ApiFactory.NextMobile();
        Assert.True(await QueueAsync(mobile, SmsKinds.Payment, Payment));

        await TurnAsync(owner, SmsGroups.ContractorMoney, on: false);
        try
        {
            await factory.RunSmsRoundAsync();
            Assert.Single(factory.Sms.SentTo(mobile));
        }
        finally
        {
            await TurnAsync(owner, SmsGroups.ContractorMoney, on: true);
        }
    }

    [Fact]
    public async Task A_turn_is_in_the_audit_and_the_page_says_since_when_and_by_whom()
    {
        var mobile = ApiFactory.NextMobile();
        var ownerId = await factory.CreateOwnerAccountAsync(mobile);
        using var owner = factory.CreateBrowserClient();
        await factory.LoginAsync(owner, mobile);
        var before = await EntriesAsync(SmsGroups.Late);

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        var turnedAt = factory.Time.GetUtcNow();
        var off = await TurnAsync(owner, SmsGroups.Late, on: false);
        try
        {
            Assert.False(off.GetProperty("isOn").GetBoolean());
            Assert.Equal("Test Owner Account", off.GetProperty("lastChange").GetProperty("by").GetString());
            var at = off.GetProperty("lastChange").GetProperty("at").GetDateTimeOffset();
            Assert.Equal(turnedAt, at, TimeSpan.FromMilliseconds(1));

            var entry = (await EntriesAsync(SmsGroups.Late)).Last();
            Assert.Equal(before.Count + 1, (await EntriesAsync(SmsGroups.Late)).Count);
            Assert.Equal(AuditAction.Updated, entry.Action);
            Assert.Equal(ownerId, entry.UserId);
            using var changes = JsonDocument.Parse(entry.Changes);
            Assert.True(changes.RootElement.GetProperty("isOn").GetProperty("old").GetBoolean());
            Assert.False(changes.RootElement.GetProperty("isOn").GetProperty("new").GetBoolean());

            // Turned to where it is already: nothing changes, so the audit has nothing more.
            var again = await TurnAsync(owner, SmsGroups.Late, on: false);
            Assert.Equal(at, again.GetProperty("lastChange").GetProperty("at").GetDateTimeOffset());
            Assert.Equal(before.Count + 1, (await EntriesAsync(SmsGroups.Late)).Count);

            var listed = (await (await owner.GetAsync(Groups, Cancel)).Body()).EnumerateArray()
                .Single(group => group.GetProperty("group").GetString() == SmsGroups.Late);
            Assert.False(listed.GetProperty("isOn").GetBoolean());
            Assert.Equal("Test Owner Account", listed.GetProperty("lastChange").GetProperty("by").GetString());
        }
        finally
        {
            await TurnAsync(owner, SmsGroups.Late, on: true);
        }

        Assert.Equal(before.Count + 2, (await EntriesAsync(SmsGroups.Late)).Count);
    }

    [Fact]
    public async Task An_unknown_group_is_not_found()
    {
        using var owner = await OwnerAsync();

        var turn = await owner.PostAsync($"{Groups}/login_code/off", null, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, turn.StatusCode);
        Assert.Equal("sms.group_not_found", await turn.ErrorCode());

        // The list's filter is checked with the other query values: a field error.
        var list = await owner.GetAsync($"{Messages}?group=login_code", Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, list.StatusCode);
        var error = Assert.Single((await list.Body()).GetProperty("errors").EnumerateArray());
        Assert.Equal("group", error.GetProperty("field").GetString());
        Assert.Equal("sms.group_not_found", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_messages_are_listed_newest_first_with_their_words_whose_number_and_whether_they_arrived()
    {
        using var owner = await OwnerAsync();
        var contractor = await owner.CreateContractorAsync(fullName: "مهدی نامی‌ده");
        var mobile = contractor.GetProperty("mobileNumber").GetString()!;

        Assert.True(await QueueAsync(mobile, SmsKinds.WorkOrderIssued, Issued));
        await factory.RunSmsRoundAsync();
        factory.Time.Advance(TimeSpan.FromSeconds(10));
        var queuedAt = factory.Time.GetUtcNow();
        Assert.True(await QueueAsync(mobile, SmsKinds.Payment, Payment));
        await factory.RunSmsRoundAsync();

        var page = await ListAsync(owner, $"search={mobile}");
        Assert.Equal(2, page.GetProperty("totalCount").GetInt32());
        var items = page.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal([SmsKinds.Payment, SmsKinds.WorkOrderIssued], items.Select(item => item.GetProperty("kind").GetString()));

        var payment = items[0];
        Assert.Equal(queuedAt, payment.GetProperty("queuedAt").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
        Assert.Equal(mobile, payment.GetProperty("mobileNumber").GetString());
        Assert.Equal("مهدی نامی‌ده", payment.GetProperty("recipient").GetString());
        Assert.Equal(SmsGroups.ContractorMoney, payment.GetProperty("group").GetString());
        Assert.Equal("یلفان: ۱۸٬۰۰۰٬۰۰۰ ریال به شبای شما واریز شد.\nلغو11", payment.GetProperty("text").GetString());
        Assert.Equal("onItsWay", payment.GetProperty("state").GetString());
        Assert.Equal(1, payment.GetProperty("attempts").GetInt32());
        Assert.Equal(JsonValueKind.Null, payment.GetProperty("failure").ValueKind);
        Assert.Equal(
            "یلفان: برگهٔ کار ۱۲۳ برای شما نوشته شد.\n۶۰ تکه، برگشت تا ۲۵ آذر\nلغو11",
            items[1].GetProperty("text").GetString());

        factory.Time.Advance(SentSms.DeliveryCheckEvery);
        await factory.RunSmsRoundAsync();

        var delivered = (await ListAsync(owner, $"search={mobile}")).GetProperty("items")[0];
        Assert.Equal("delivered", delivered.GetProperty("state").GetString());
        Assert.Equal("10", delivered.GetProperty("deliveryCode").GetString());
    }

    [Fact]
    public async Task Each_message_says_where_it_is()
    {
        using var owner = await OwnerAsync();
        var waiting = ApiFactory.NextMobile();
        var retrying = ApiFactory.NextMobile();
        var refused = ApiFactory.NextMobile();
        var lost = ApiFactory.NextMobile();
        factory.Sms.FailFor(retrying, "418");
        factory.Sms.RefuseFor(refused, "411");
        factory.Sms.DeliveryFor(lost, SmsDelivery.NotDelivered, "6");

        // The two that go first, then the one that ends the round's sending, then one left waiting.
        Assert.True(await QueueAsync(refused, SmsKinds.Payment, Payment));
        Assert.True(await QueueAsync(lost, SmsKinds.Payment, Payment));
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(await QueueAsync(retrying, SmsKinds.Payment, Payment));
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(await QueueAsync(waiting, SmsKinds.Payment, Payment));
        await factory.RunSmsRoundAsync();
        factory.Time.Advance(SentSms.DeliveryCheckEvery);
        factory.Sms.FailFor(waiting, "timeout");
        await factory.RunSmsRoundAsync();
        factory.Sms.SucceedFor(waiting);

        try
        {
            var gone = await OnlyAsync(owner, refused);
            Assert.Equal("failed", gone.GetProperty("state").GetString());
            Assert.Equal("411", gone.GetProperty("failure").GetString());

            var notDelivered = await OnlyAsync(owner, lost);
            Assert.Equal("notDelivered", notDelivered.GetProperty("state").GetString());
            Assert.Equal("6", notDelivered.GetProperty("deliveryCode").GetString());

            var again = await OnlyAsync(owner, retrying);
            Assert.Equal("retrying", again.GetProperty("state").GetString());
            Assert.Equal("418", again.GetProperty("failure").GetString());
            Assert.NotEqual(JsonValueKind.Null, again.GetProperty("nextAttemptAt").ValueKind);
        }
        finally
        {
            // Ended, so a later test's round does not meet them first.
            factory.Sms.RefuseFor(retrying, "411");
            factory.Sms.RefuseFor(waiting, "411");
            factory.Time.Advance(TimeSpan.FromHours(1));
            await factory.RunSmsRoundAsync();
            await factory.RunSmsRoundAsync();
        }
    }

    [Fact]
    public async Task A_message_waiting_for_its_first_try_is_queued()
    {
        // The provider holds its answer, so even a round of the worker's own leaves it queued: a
        // message is saved only once its send has answered.
        using var owner = await OwnerAsync();
        var mobile = ApiFactory.NextMobile();
        factory.Sms.HoldFor(mobile);
        try
        {
            Assert.True(await QueueAsync(mobile, SmsKinds.Payment, Payment));

            var item = await OnlyAsync(owner, mobile);
            Assert.Equal("queued", item.GetProperty("state").GetString());
            Assert.Equal(0, item.GetProperty("attempts").GetInt32());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("sentAt").ValueKind);
        }
        finally
        {
            factory.Sms.Release(mobile);
            await factory.RunSmsRoundAsync();
        }
    }

    [Fact]
    public async Task The_list_narrows_to_one_group_and_finds_by_a_name_or_part_of_the_number()
    {
        using var owner = await OwnerAsync();
        var contractor = await owner.CreateContractorAsync(fullName: "رحیم جستجوپذیر");
        var mobile = contractor.GetProperty("mobileNumber").GetString()!;
        var manager = await factory.CreateUserAsync(Role.Manager);
        Assert.True(await QueueAsync(mobile, SmsKinds.Payment, Payment));
        Assert.True(await QueueAsync(mobile, SmsKinds.WorkOrderIssued, Issued));
        Assert.True(await QueueAsync(manager, SmsKinds.LateSummary, new() { ["count"] = "3" }));

        var money = await ListAsync(owner, $"search={mobile}&group={SmsGroups.ContractorMoney}");
        Assert.Equal([SmsKinds.Payment], Kinds(money));

        var byName = await ListAsync(owner, "search=جستجوپذیر");
        Assert.Equal([SmsKinds.Payment, SmsKinds.WorkOrderIssued], Kinds(byName).Order());

        var byPart = await ListAsync(owner, $"search={mobile[^7..]}");
        Assert.Equal([SmsKinds.Payment, SmsKinds.WorkOrderIssued], Kinds(byPart).Order());

        // The manager's summary, named by his user and found by it.
        var staff = await ListAsync(owner, $"search={manager}");
        var summary = Assert.Single(staff.GetProperty("items").EnumerateArray());
        Assert.Equal("Test Manager", summary.GetProperty("recipient").GetString());
        Assert.Equal(SmsGroups.Late, summary.GetProperty("group").GetString());

        Assert.Equal(0, (await ListAsync(owner, "search=نام‌بی‌صاحب")).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task A_group_with_no_row_reads_as_on_queues_its_messages_and_a_turn_makes_its_row()
    {
        // A migration forgotten for a new group must not silently stop its messages, and the owner
        // must be able to turn the switch the page shows him (ADR 0055 point 5; the review of 10.1b).
        using var owner = await OwnerAsync();
        var mobile = ApiFactory.NextMobile();
        await RemoveSwitchAsync(SmsGroups.ContractorWork);

        // The removal above is audited too, by nobody: a moment before the turn, or either could be read as the last.
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        try
        {
            Assert.True(await QueueAsync(mobile, SmsKinds.WorkOrderIssued, Issued));
            var listed = (await (await owner.GetAsync(Groups, Cancel)).Body()).EnumerateArray()
                .Single(group => group.GetProperty("group").GetString() == SmsGroups.ContractorWork);
            Assert.True(listed.GetProperty("isOn").GetBoolean());

            var off = await TurnAsync(owner, SmsGroups.ContractorWork, on: false);
            Assert.False(off.GetProperty("isOn").GetBoolean());
            Assert.Equal("Test Owner Account", off.GetProperty("lastChange").GetProperty("by").GetString());
            Assert.False(await IsOnAsync(SmsGroups.ContractorWork));
            Assert.False(await QueueAsync(mobile, SmsKinds.WorkOrderCancelled, new() { ["number"] = "123" }));
        }
        finally
        {
            await TurnAsync(owner, SmsGroups.ContractorWork, on: true);
        }

        Assert.Equal([SmsKinds.WorkOrderIssued], await KindsSentToAsync(mobile));
    }

    [Fact]
    public async Task A_staff_user_whose_name_has_arabic_letters_is_found_by_it()
    {
        // A staff name is stored only trimmed, unlike a contractor's: «علي» with the Arabic «ي»
        // is still found, whichever letters the owner types (found by the review of 10.1b).
        using var owner = await OwnerAsync();
        var mobile = ApiFactory.NextMobile();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(User.Create("علي كرمانيان", MobileNumber.Create(mobile).Value, Role.Manager, factory.Time.GetUtcNow()).Value);
            await db.SaveChangesAsync(Cancel);
        }

        Assert.True(await QueueAsync(mobile, SmsKinds.LateSummary, new() { ["count"] = "2" }));

        foreach (var search in new[] { "کرمانیان", "علی کرمان", "علي كرمان" })
        {
            var item = Assert.Single((await ListAsync(owner, $"search={search}")).GetProperty("items").EnumerateArray());
            Assert.Equal(mobile, item.GetProperty("mobileNumber").GetString());
            Assert.Equal("علي كرمانيان", item.GetProperty("recipient").GetString());
        }
    }

    [Fact]
    public async Task A_login_code_is_never_listed()
    {
        // The developer's decision (1405/09/20): nobody reaches the login codes, not even their
        // record, though the code itself is in no column.
        using var owner = await OwnerAsync();
        var user = await factory.CreateUserAsync(Role.Operator);
        using (var client = factory.CreateBrowserClient())
        {
            await factory.LoginAsync(client, user);
        }

        await factory.WaitForLoginCodesAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var number = MobileNumber.Create(user).Value;
            Assert.True(await scope.ServiceProvider.GetRequiredService<AppDbContext>().SentSms
                .AnyAsync(sms => sms.MobileNumber == number && sms.Kind == SmsKinds.LoginCode, Cancel));
        }

        Assert.Equal(0, (await ListAsync(owner, $"search={user}")).GetProperty("totalCount").GetInt32());
        var all = await ListAsync(owner, "pageSize=100");
        Assert.DoesNotContain(
            all.GetProperty("items").EnumerateArray(),
            item => SmsKinds.IsLoginCode(item.GetProperty("kind").GetString()!));
    }

    [Fact]
    public async Task Pages_and_search_are_checked()
    {
        using var owner = await OwnerAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{Messages}?page=0", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{Messages}?pageSize=101", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{Messages}?search={new string('ا', 101)}", Cancel)).StatusCode);
    }

    private static List<string?> Kinds(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("kind").GetString()).ToList();

    private static async Task<JsonElement> ListAsync(HttpClient owner, string query)
    {
        var response = await owner.GetAsync($"{Messages}?{query}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static async Task<JsonElement> OnlyAsync(HttpClient owner, string mobile) =>
        Assert.Single((await ListAsync(owner, $"search={mobile}")).GetProperty("items").EnumerateArray());

    private static async Task<JsonElement> TurnAsync(HttpClient owner, string group, bool on)
    {
        var response = await owner.PostAsync($"{Groups}/{group}/{(on ? "on" : "off")}", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private async Task<bool> QueueAsync(string mobile, string kind, Dictionary<string, string> values)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var queued = await scope.ServiceProvider.GetRequiredService<IOutgoingSms>()
            .AddAsync(new SmsMessage(MobileNumber.Create(mobile).Value, kind, values), Cancel);
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync(Cancel);
        return queued;
    }

    private async Task<List<string>> KindsSentToAsync(string mobile)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var number = MobileNumber.Create(mobile).Value;
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().SentSms.AsNoTracking()
            .Where(sms => sms.MobileNumber == number)
            .Select(sms => sms.Kind)
            .ToListAsync(Cancel);
    }

    private async Task RemoveSwitchAsync(string group)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SmsSwitches.Remove(await db.SmsSwitches.SingleAsync(row => row.Group == group, Cancel));
        await db.SaveChangesAsync(Cancel);
    }

    private async Task<bool> IsOnAsync(string group)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().SmsSwitches.AsNoTracking()
            .Where(row => row.Group == group).Select(row => row.IsOn).SingleAsync(Cancel);
    }

    private async Task<List<AuditEntry>> EntriesAsync(string group)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.AsNoTracking()
            .Where(entry => entry.EntityType == AuditedTables.SmsSwitches && entry.EntityId == group)
            .OrderBy(entry => entry.OccurredAt)
            .ToListAsync(Cancel);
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
}
