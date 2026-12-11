using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Notifications;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>
/// The SMS queue (ADR 0054), against the test's stand-in provider: a business message is stored
/// by the save that holds its event and sent after it, tried again with the same local id when
/// the provider fails, given up when it refuses the message or after a day, and each message's
/// delivery is asked about until the provider gives a final answer or no longer knows. The
/// worker's own rounds also run every few seconds; a test runs one when it needs it, and asserts
/// only what is true whichever round sent a message.
/// </summary>
public sealed class SmsQueueTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Dictionary<string, string> Payment = new() { ["amount"] = "18000000" };

    [Fact]
    public async Task A_payment_notice_is_queued_sent_once_with_its_local_id_delivered_and_its_status_recorded()
    {
        var mobile = ApiFactory.NextMobile();

        await QueueAsync(mobile, SmsKinds.Payment, Payment);
        await factory.RunSmsRoundAsync();

        var sent = await RowAsync(mobile);
        Assert.Equal(SentSmsOutcome.Accepted, sent.Outcome);
        Assert.Equal("Test", sent.Provider);
        Assert.NotNull(sent.ProviderMessageId);
        Assert.Equal(1, sent.Attempts);
        Assert.Equal("18000000", sent.Values!["amount"]);
        var message = Assert.Single(factory.Sms.SentTo(mobile));
        Assert.Equal(SmsKinds.Payment, message.Kind);
        Assert.Equal(sent.LocalId, message.LocalId);
        Assert.Equal("18000000", message.Values["amount"]);
        Assert.Null(sent.Delivery);

        factory.Time.Advance(SentSms.DeliveryCheckEvery);
        await factory.RunSmsRoundAsync();

        var delivered = await RowAsync(mobile);
        Assert.Equal(SmsDelivery.Delivered, delivered.Delivery);
        Assert.Equal("10", delivered.DeliveryCode);
        Assert.NotNull(delivered.DeliveryCheckedAt);
    }

    [Fact]
    public async Task A_notice_is_saved_with_its_event_or_not_at_all()
    {
        // The save fails on another row (a login number already taken): the notice goes with it.
        var taken = await factory.CreateUserAsync(Role.Operator);
        var mobile = ApiFactory.NextMobile();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<IOutgoingSms>()
                .AddAsync(new SmsMessage(MobileNumber.Create(mobile).Value, SmsKinds.Payment, Payment), Cancel));
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(User.Create("Second", MobileNumber.Create(taken).Value, Role.Operator, factory.Time.GetUtcNow()).Value);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Cancel));
        }

        await factory.RunSmsRoundAsync();

        Assert.Null(await FindRowAsync(mobile));
        Assert.Empty(factory.Sms.SentTo(mobile));
    }

    [Fact]
    public async Task A_provider_that_fails_is_tried_again_after_the_waits_with_the_same_local_id()
    {
        var mobile = ApiFactory.NextMobile();
        factory.Sms.FailFor(mobile, "network");

        await QueueAsync(mobile, SmsKinds.Payment, Payment);
        await factory.RunSmsRoundAsync();

        var waiting = await RowAsync(mobile);
        Assert.Equal(SentSmsOutcome.Queued, waiting.Outcome);
        Assert.Equal(1, waiting.Attempts);
        Assert.Equal("network", waiting.Failure);
        Assert.Equal(factory.Time.GetUtcNow().AddMinutes(1), waiting.NextAttemptAt!.Value, TimeSpan.FromSeconds(5));

        // Not before its wait is over.
        await factory.RunSmsRoundAsync();
        Assert.Single(factory.Sms.SentTo(mobile));

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        await factory.RunSmsRoundAsync();
        Assert.Equal(2, (await RowAsync(mobile)).Attempts);

        factory.Sms.SucceedFor(mobile);
        factory.Time.Advance(TimeSpan.FromMinutes(5));
        await factory.RunSmsRoundAsync();

        var sent = await RowAsync(mobile);
        Assert.Equal(SentSmsOutcome.Accepted, sent.Outcome);
        Assert.Equal(3, sent.Attempts);
        Assert.Null(sent.Failure);
        Assert.All(factory.Sms.SentTo(mobile), message => Assert.Equal(sent.LocalId, message.LocalId));
        Assert.Equal(3, factory.Sms.SentTo(mobile).Count);
    }

    [Fact]
    public async Task A_failure_worth_trying_again_ends_the_rounds_sending_and_the_next_message_goes_in_the_next_round()
    {
        // The provider failing is not the message's fault: the next would only wait out the same
        // timeout. Queued a second apart, so the failing one is first.
        var failing = ApiFactory.NextMobile();
        var next = ApiFactory.NextMobile();
        factory.Sms.FailFor(failing, "timeout");
        await QueueAsync(failing, SmsKinds.Payment, Payment);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await QueueAsync(next, SmsKinds.Payment, Payment);

        await factory.RunSmsRoundAsync();
        await factory.RunSmsRoundAsync();

        Assert.Single(factory.Sms.SentTo(failing));
        Assert.Equal(SentSmsOutcome.Queued, (await RowAsync(failing)).Outcome);
        Assert.Equal(SentSmsOutcome.Accepted, (await RowAsync(next)).Outcome);

        // Ended, so a later test's round does not meet it first.
        factory.Sms.RefuseFor(failing, "411");
        factory.Time.Advance(TimeSpan.FromMinutes(1));
        await factory.RunSmsRoundAsync();
        Assert.Equal(SentSmsOutcome.Failed, (await RowAsync(failing)).Outcome);
    }

    [Fact]
    public async Task A_message_that_cannot_be_worded_is_given_up_at_once_and_holds_none_behind_it()
    {
        // A bug, as a malformed value would be: it would throw in every round (found by the review of 10.1).
        var broken = ApiFactory.NextMobile();
        var next = ApiFactory.NextMobile();
        await QueueAsync(broken, SmsKinds.WorkOrderIssued, new() { ["number"] = "1", ["pieces"] = "1", ["dueOn"] = "not-a-day" });
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        await QueueAsync(next, SmsKinds.Payment, Payment);

        await factory.RunSmsRoundAsync();

        var given = await RowAsync(broken);
        Assert.Equal(SentSmsOutcome.Failed, given.Outcome);
        Assert.Equal("error", given.Failure);
        Assert.Empty(factory.Sms.SentTo(broken));
        Assert.Equal(SentSmsOutcome.Accepted, (await RowAsync(next)).Outcome);
    }

    [Fact]
    public async Task A_provider_that_repeats_an_id_in_its_answer_does_not_stop_the_asking()
    {
        var mobile = ApiFactory.NextMobile();
        await QueueAsync(mobile, SmsKinds.Payment, Payment);
        await factory.RunSmsRoundAsync();

        factory.Sms.RepeatReports = true;
        try
        {
            factory.Time.Advance(SentSms.DeliveryCheckEvery);
            await factory.RunSmsRoundAsync();
        }
        finally
        {
            factory.Sms.RepeatReports = false;
        }

        Assert.Equal(SmsDelivery.Delivered, (await RowAsync(mobile)).Delivery);
    }

    [Fact]
    public async Task A_message_the_provider_refuses_for_good_is_given_up_at_once()
    {
        var mobile = ApiFactory.NextMobile();
        factory.Sms.RefuseFor(mobile, "411");

        await QueueAsync(mobile, SmsKinds.Payment, Payment);
        await factory.RunSmsRoundAsync();
        factory.Time.Advance(TimeSpan.FromHours(1));
        await factory.RunSmsRoundAsync();

        var row = await RowAsync(mobile);
        Assert.Equal(SentSmsOutcome.Failed, row.Outcome);
        Assert.Equal("411", row.Failure);
        Assert.Single(factory.Sms.SentTo(mobile));
    }

    [Fact]
    public async Task A_message_still_failing_after_a_day_is_given_up_with_the_last_reason()
    {
        var mobile = ApiFactory.NextMobile();
        factory.Sms.FailFor(mobile, "418");

        await QueueAsync(mobile, SmsKinds.Payment, Payment);
        await factory.RunSmsRoundAsync();
        factory.Time.Advance(SentSms.GiveUpAfter + TimeSpan.FromMinutes(1));
        await factory.RunSmsRoundAsync();

        var row = await RowAsync(mobile);
        Assert.Equal(SentSmsOutcome.Failed, row.Outcome);
        Assert.Equal("418", row.Failure);

        // Given up without another send: a day late, it is no longer news.
        Assert.Single(factory.Sms.SentTo(mobile));
    }

    [Fact]
    public async Task A_message_the_provider_says_nothing_about_is_asked_again_in_five_minutes_and_is_unknown_after_48_hours()
    {
        var mobile = ApiFactory.NextMobile();
        factory.Sms.DeliveryFor(mobile, null);
        await QueueAsync(mobile, SmsKinds.Payment, Payment);
        await factory.RunSmsRoundAsync();
        var id = (await RowAsync(mobile)).ProviderMessageId!;

        factory.Time.Advance(SentSms.DeliveryCheckEvery);
        await factory.RunSmsRoundAsync();
        await factory.RunSmsRoundAsync();

        var asked = await RowAsync(mobile);
        Assert.Null(asked.Delivery);
        Assert.NotNull(asked.DeliveryCheckedAt);
        Assert.Single(factory.Sms.Checks, ids => ids.Contains(id));

        factory.Time.Advance(SentSms.DeliveryKnownFor);
        await factory.RunSmsRoundAsync();

        Assert.Equal(SmsDelivery.Unknown, (await RowAsync(mobile)).Delivery);
    }

    [Fact]
    public async Task A_message_not_delivered_is_recorded_so_and_not_asked_about_again()
    {
        var mobile = ApiFactory.NextMobile();
        factory.Sms.DeliveryFor(mobile, SmsDelivery.NotDelivered, "11");
        await QueueAsync(mobile, SmsKinds.Payment, Payment);
        await factory.RunSmsRoundAsync();
        var id = (await RowAsync(mobile)).ProviderMessageId!;

        factory.Time.Advance(SentSms.DeliveryCheckEvery);
        await factory.RunSmsRoundAsync();
        factory.Time.Advance(SentSms.DeliveryCheckEvery);
        await factory.RunSmsRoundAsync();

        var row = await RowAsync(mobile);
        Assert.Equal(SmsDelivery.NotDelivered, row.Delivery);
        Assert.Equal("11", row.DeliveryCode);
        Assert.Single(factory.Sms.Checks, ids => ids.Contains(id));
    }

    [Fact]
    public async Task A_login_codes_delivery_is_fetched_onto_its_row_too()
    {
        var mobile = await factory.CreateUserAsync(Role.Operator);
        using var client = factory.CreateBrowserClient();

        await client.RequestCode(mobile);
        await factory.WaitForLoginCodesAsync();
        factory.Time.Advance(SentSms.DeliveryCheckEvery);
        await factory.RunSmsRoundAsync();

        var row = await RowAsync(mobile);
        Assert.Equal(SmsKinds.LoginCode, row.Kind);
        Assert.Equal(SmsDelivery.Delivered, row.Delivery);
        Assert.Null(row.Values);
    }

    [Fact]
    public async Task Another_providers_messages_are_not_asked_about_and_are_unknown_after_48_hours()
    {
        // Sent through Kavenegar before the provider changed: its ids mean nothing to this one.
        var mobile = ApiFactory.NextMobile();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = factory.Time.GetUtcNow();
            db.SentSms.Add(SentSms.Accepted(MobileNumber.Create(mobile).Value, SmsKinds.LoginCode, "Kavenegar", "kavenegar-77", now, now));
            await db.SaveChangesAsync(Cancel);
        }

        factory.Time.Advance(SentSms.DeliveryCheckEvery);
        await factory.RunSmsRoundAsync();
        Assert.DoesNotContain(factory.Sms.Checks, ids => ids.Contains("kavenegar-77"));

        factory.Time.Advance(SentSms.DeliveryKnownFor);
        await factory.RunSmsRoundAsync();
        Assert.Equal(SmsDelivery.Unknown, (await RowAsync(mobile)).Delivery);
    }

    [Fact]
    public async Task A_kind_with_no_words_is_never_queued()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var outgoing = scope.ServiceProvider.GetRequiredService<IOutgoingSms>();

        await Assert.ThrowsAsync<ArgumentException>(() => outgoing.AddAsync(
            new SmsMessage(MobileNumber.Create(ApiFactory.NextMobile()).Value, "no_such_kind", Payment), Cancel));
    }

    private async Task QueueAsync(string mobile, string kind, Dictionary<string, string> values)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<IOutgoingSms>()
            .AddAsync(new SmsMessage(MobileNumber.Create(mobile).Value, kind, values), Cancel));
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync(Cancel);
    }

    private async Task<SentSms> RowAsync(string mobile) =>
        await FindRowAsync(mobile) ?? throw new InvalidOperationException($"No SMS row for {mobile}.");

    private async Task<SentSms?> FindRowAsync(string mobile)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var number = MobileNumber.Create(mobile).Value;
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().SentSms.AsNoTracking()
            .SingleOrDefaultAsync(row => row.MobileNumber == number, Cancel);
    }
}
