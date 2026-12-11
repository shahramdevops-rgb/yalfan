using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Sms;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Sms.LateNoticeHelpers;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>
/// A late work order's message to its contractor (task 10.5b, ADR 0057; `docs/design/sms.md`): at
/// 09:00 Tehran time on the day after its return day, while pieces are still with him, once per
/// work order ever; never from 20:00 on; not while «دیرکرد» is off, and not later for a work order
/// found late then. The roadmap's check: a late work order sends its contractor exactly one message.
/// The manager's summary is <see cref="LateSummaryTests"/>'s, on a database of its own.
/// </summary>
public sealed class LateNoticeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_late_work_order_tells_its_contractor_once_from_nine_the_pieces_still_with_him()
    {
        factory.NextDayAt(8);
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, mobile) = await client.ContractorAsync();
        var workOrder = await client.IssueWorkOrderAsync(60, CardRate, contractor, dueOn: factory.Today());
        await client.RecordDeliveryAsync(workOrder, 1, accepted: 38, rework: 2);
        var number = await client.NumberAsync(workOrder);

        // The next day: late, but not before 09:00.
        factory.NextDayAt(8, 59);
        Assert.False(await factory.RunLateNoticesAsync());
        Assert.Empty(await factory.QueuedAsync(mobile, SmsKinds.WorkOrderLate));

        // The two sent back to be fixed are still with him too.
        factory.TodayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());
        Assert.Equal([Values(("number", number), ("pieces", "22"))], await factory.QueuedAsync(mobile, SmsKinds.WorkOrderLate));

        // Sent by the queue's next round, a few seconds later in the real API.
        await factory.RunSmsRoundAsync();
        Assert.Single(factory.Sms.SentTo(mobile), message => message.Kind == SmsKinds.WorkOrderLate);

        // Asked again the same day (the worker's next minute, or the API started again): nothing.
        factory.TodayAt(9, 1);
        Assert.False(await factory.RunLateNoticesAsync());

        // Still late the day after: never a second message.
        factory.NextDayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());
        Assert.Single(await factory.QueuedAsync(mobile, SmsKinds.WorkOrderLate));
        await factory.RunSmsRoundAsync();
        Assert.Single(factory.Sms.SentTo(mobile), message => message.Kind == SmsKinds.WorkOrderLate);
    }

    [Fact]
    public async Task A_work_order_due_today_all_back_or_cancelled_is_not_told()
    {
        factory.NextDayAt(8);
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (dueTomorrow, dueTomorrowMobile) = await client.ContractorAsync();
        var (allBack, allBackMobile) = await client.ContractorAsync();
        var (cancelled, cancelledMobile) = await client.ContractorAsync();

        await client.IssueWorkOrderAsync(10, CardRate, dueTomorrow, dueOn: factory.Today().AddDays(1));
        var back = await client.IssueWorkOrderAsync(10, CardRate, allBack, dueOn: factory.Today());
        await client.RecordDeliveryAsync(back, 1, accepted: 9, rejected: 1);
        var mistake = await client.IssueWorkOrderAsync(10, CardRate, cancelled, dueOn: factory.Today());
        await client.CancelWorkOrderAsync(mistake, 1);

        factory.NextDayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());

        Assert.Empty(await factory.QueuedAsync(dueTomorrowMobile, SmsKinds.WorkOrderLate));
        Assert.Empty(await factory.QueuedAsync(allBackMobile, SmsKinds.WorkOrderLate));
        Assert.Empty(await factory.QueuedAsync(cancelledMobile, SmsKinds.WorkOrderLate));
    }

    [Fact]
    public async Task From_eight_in_the_evening_the_day_s_run_waits_for_the_next_morning()
    {
        factory.NextDayAt(8);
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (contractor, mobile) = await client.ContractorAsync();
        await client.IssueWorkOrderAsync(30, CardRate, contractor, dueOn: factory.Today());

        // The API was down all day, back at 20:00: so an SMS never wakes anyone, nothing goes.
        factory.NextDayAt(20);
        Assert.False(await factory.RunLateNoticesAsync());
        Assert.Empty(await factory.QueuedAsync(mobile, SmsKinds.WorkOrderLate));

        factory.NextDayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());
        Assert.Single(await factory.QueuedAsync(mobile, SmsKinds.WorkOrderLate));
    }

    [Fact]
    public async Task A_check_taken_back_after_the_day_s_run_tells_him_the_next_morning()
    {
        factory.NextDayAt(8);
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, mobile) = await client.ContractorAsync();
        var workOrder = await client.IssueWorkOrderAsync(10, CardRate, contractor, dueOn: factory.Today());
        var number = await client.NumberAsync(workOrder);
        var checkedOnce = await client.RecordDeliveryAsync(workOrder, 1, accepted: 10);

        // All back by its return day: the next day's run finds nothing late.
        factory.NextDayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());

        // At 10:00 the check is found typed on the wrong work order: its ten pieces are out again, late.
        factory.TodayAt(10);
        using var later = await factory.CreateClientAsAsync(Role.Manager);
        await later.CorrectDeliveryAsync(workOrder, checkedOnce.DeliveryNumbered(1), 2, "روی برگهٔ کار دیگری بود", accepted: 0);
        Assert.False(await factory.RunLateNoticesAsync());
        Assert.Empty(await factory.QueuedAsync(mobile, SmsKinds.WorkOrderLate));

        factory.NextDayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());
        Assert.Equal([Values(("number", number), ("pieces", "10"))], await factory.QueuedAsync(mobile, SmsKinds.WorkOrderLate));
    }

    [Fact]
    public async Task While_late_is_off_nothing_is_queued_and_a_work_order_found_late_then_is_not_told_once_it_is_on()
    {
        factory.NextDayAt(8);
        Guid foundWhileOff;
        string offMobile;
        using (var owner = await factory.CreateClientAsAsync(Role.Owner))
        {
            (var contractor, offMobile) = await owner.ContractorAsync();
            foundWhileOff = await owner.IssueWorkOrderAsync(20, CardRate, contractor, dueOn: factory.Today());
            await owner.TurnAsync(SmsGroups.Late, on: false);
        }

        try
        {
            factory.NextDayAt(9);
            Assert.True(await factory.RunLateNoticesAsync());
            Assert.Empty(await factory.QueuedAsync(offMobile, SmsKinds.WorkOrderLate));

            // Recorded all the same, as found while the group was off.
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var notice = await scope.ServiceProvider.GetRequiredService<AppDbContext>().LateNotices.AsNoTracking()
                    .SingleAsync(row => row.WorkOrderId == foundWhileOff, Cancel);
                Assert.False(notice.Told);
                Assert.Equal(factory.Today(), notice.FoundOn);
            }

            using var owner = await factory.CreateClientAsAsync(Role.Owner);
            await owner.TurnAsync(SmsGroups.Late, on: true);
            var (other, onMobile) = await owner.ContractorAsync();
            await owner.IssueWorkOrderAsync(5, CardRate, other, dueOn: factory.Today());

            // A group off stops only what comes after (ADR 0055): the one found then stays untold,
            // the one late since the group is on is told.
            factory.NextDayAt(9);
            Assert.True(await factory.RunLateNoticesAsync());
            Assert.Empty(await factory.QueuedAsync(offMobile, SmsKinds.WorkOrderLate));
            Assert.Single(await factory.QueuedAsync(onMobile, SmsKinds.WorkOrderLate));
        }
        finally
        {
            using var owner = await factory.CreateClientAsAsync(Role.Owner);
            await owner.TurnAsync(SmsGroups.Late, on: true);
        }
    }

    [Fact]
    public async Task The_api_s_worker_runs_the_day_s_run_once_it_starts_within_the_day_s_hours()
    {
        factory.NextDayAt(9, 30);
        var day = factory.Today();

        // The tests leave the worker out of the API (ApiFactory); this one starts one of its own.
        using var worker = new LateNoticeDispatcher(
            factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<LateNoticeDispatcher>.Instance);
        await worker.StartAsync(Cancel);
        try
        {
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
            wait.CancelAfter(TimeSpan.FromSeconds(10));
            while (!await DayRanAsync(day))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), wait.Token);
            }
        }
        finally
        {
            await worker.StopAsync(Cancel);
        }

        Assert.False(await factory.RunLateNoticesAsync());
    }

    private async Task<bool> DayRanAsync(DateOnly day)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().LateNoticeDays.AnyAsync(run => run.Day == day, Cancel);
    }
}
