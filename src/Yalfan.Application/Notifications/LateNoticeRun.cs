using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Notifications;

namespace Yalfan.Application.Notifications;

/// <summary>
/// The day's run of the late messages (task 10.5b, ADR 0057). The background worker in
/// Infrastructure asks it every minute; it runs once a workshop day, from 09:00 Tehran time and
/// never from 20:00 on, so an SMS never wakes anyone.
/// </summary>
public interface ILateNoticeRun
{
    /// <summary>
    /// Runs the day's late messages if it is time and today's run has not happened; answers
    /// whether it ran.
    /// </summary>
    Task<bool> RunIfDueAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The numbers the day's summary goes to, from the settings (<c>LateNotices:SummaryTo</c>), never
/// from the repository: real numbers stay in the server's <c>.env</c>. The developer chose the
/// owner's one number for now (1405/09/21: «فقط فعلا مالک بره»); another is added there later.
/// </summary>
public sealed record LateSummaryRecipients(IReadOnlyList<MobileNumber> Numbers);

/// <summary>
/// Once a day, in one save: every work order late today that was never found late before tells its
/// contractor, once ever (<see cref="LateNotice"/>); and when any work order is late, one summary
/// goes to each number of <see cref="LateSummaryRecipients"/> that an active staff user logs in
/// with, the count of every work order late today, as the home page lists them. Late is
/// <c>WorkOrder.IsLateOn</c>, the rule of the order's progress, the report and the home page (ADR
/// 0042, ADR 0043), so a message and the panel never disagree. While «دیرکرد» is off nothing is
/// queued (ADR 0055), but the work orders found late are still recorded, so they are not told once
/// it is on again (decided on 10.5b's plan); the next days' summaries count them.
/// </summary>
internal sealed partial class LateNoticeRun(
    IAppDbContext db,
    IClock clock,
    ContractorNotices contractors,
    IOutgoingSms sms,
    LateSummaryRecipients summary,
    ILogger<LateNoticeRun> logger) : ILateNoticeRun
{
    /// <summary>The day's run starts at 09:00 in Tehran (`docs/design/sms.md`).</summary>
    public static readonly TimeOnly From = new(9, 0);

    /// <summary>
    /// From 20:00 the day's run waits for the next morning, so an SMS never wakes anyone (decided on
    /// 10.5b's plan). A day the API was down from 09:00 to 20:00 has no run: its late work orders
    /// are told the next morning, and that day's summary is not sent.
    /// </summary>
    public static readonly TimeOnly Until = new(20, 0);

    public async Task<bool> RunIfDueAsync(CancellationToken cancellationToken)
    {
        var now = clock.WorkshopNow;
        var time = TimeOnly.FromDateTime(now.DateTime);
        if (time < From || time >= Until)
        {
            return false;
        }

        var today = DateOnly.FromDateTime(now.DateTime);
        if (await db.LateNoticeDays.AnyAsync(run => run.Day == today, cancellationToken))
        {
            return false;
        }

        // The pieces still out are the Domain's own count over a work order's rows, as the work not
        // returned reads them (ADR 0043); only unsettled work orders past their return day are read.
        var late = (await db.WorkOrders.AsNoTracking()
                .Include(workOrder => workOrder.Deliveries)
                .Where(workOrder => workOrder.SettlementId == null && workOrder.DueOn < today)
                .ToListAsync(cancellationToken))
            .Where(workOrder => workOrder.IsLateOn(today))
            .OrderBy(workOrder => workOrder.Number)
            .ToList();

        var lateIds = late.Select(workOrder => workOrder.Id).ToList();
        var foundBefore = (await db.LateNotices.AsNoTracking()
                .Where(notice => lateIds.Contains(notice.WorkOrderId))
                .Select(notice => notice.WorkOrderId)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var told = 0;
        foreach (var workOrder in late.Where(workOrder => !foundBefore.Contains(workOrder.Id)))
        {
            // One after another: each reads the switch and the mobile on this DbContext (ADR 0056 point 3).
            var queued = await contractors.WorkOrderLateAsync(workOrder, cancellationToken);
            db.LateNotices.Add(LateNotice.Found(workOrder.Id, today, queued));
            told += queued ? 1 : 0;
        }

        var summaries = late.Count == 0 ? 0 : await QueueSummariesAsync(late.Count, cancellationToken);

        // Saved with the messages: if the save fails, nothing was queued and the next minute tries
        // again; once it is saved, the key of the day keeps a second run out.
        db.LateNoticeDays.Add(LateNoticeDay.Ran(today, late.Count, clock.UtcNow));
        await db.SaveChangesAsync(cancellationToken);

        LogRan(logger, today, late.Count, late.Count - foundBefore.Count, told, summaries);
        return true;
    }

    private async Task<int> QueueSummariesAsync(int lateCount, CancellationToken cancellationToken)
    {
        if (summary.Numbers.Count == 0)
        {
            LogNoSummaryNumber(logger, lateCount);
            return 0;
        }

        // Only a number an active staff user logs in with now: a number typed wrong in the settings,
        // or one of someone who has left, never receives the workshop's figures.
        var staffNumbers = (await db.Users.AsNoTracking()
                .Where(user => user.IsActive && user.Role != Role.Contractor)
                .SelectMany(user => user.LoginNumbers)
                .Where(number => number.IsActive)
                .Select(number => number.MobileNumber)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var values = new Dictionary<string, string> { ["count"] = lateCount.ToString(CultureInfo.InvariantCulture) };
        var queued = 0;
        foreach (var number in summary.Numbers.Distinct())
        {
            if (!staffNumbers.Contains(number))
            {
                LogNotStaff(logger);
                continue;
            }

            queued += await sms.AddAsync(new SmsMessage(number, SmsKinds.LateSummary, values), cancellationToken) ? 1 : 0;
        }

        return queued;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Late messages of {Day}: {Late} work orders late, {Found} found late today, {Told} told, {Summaries} summaries queued")]
    private static partial void LogRan(ILogger logger, DateOnly day, int late, int found, int told, int summaries);

    [LoggerMessage(Level = LogLevel.Warning, Message = "LateNotices:SummaryTo names no number, so the summary of {Late} late work orders went to nobody")]
    private static partial void LogNoSummaryNumber(ILogger logger, int late);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A number in LateNotices:SummaryTo is not an active staff user's login number; it got no summary")]
    private static partial void LogNotStaff(ILogger logger);
}
