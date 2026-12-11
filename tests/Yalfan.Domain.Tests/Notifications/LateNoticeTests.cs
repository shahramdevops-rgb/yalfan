using Yalfan.Domain.Notifications;

namespace Yalfan.Domain.Tests.Notifications;

public class LateNoticeTests
{
    private static readonly DateOnly Day = new(2026, 12, 13);

    [Fact]
    public void A_late_notice_names_its_work_order_its_day_and_whether_it_was_told()
    {
        var workOrder = Guid.CreateVersion7();

        var told = LateNotice.Found(workOrder, Day, told: true);
        var untold = LateNotice.Found(workOrder, Day, told: false);

        Assert.Equal(workOrder, told.WorkOrderId);
        Assert.Equal(Day, told.FoundOn);
        Assert.True(told.Told);
        Assert.False(untold.Told);
    }

    [Fact]
    public void A_late_notice_needs_its_work_order() =>
        Assert.Throws<ArgumentException>(() => LateNotice.Found(Guid.Empty, Day, told: true));

    [Fact]
    public void A_day_run_keeps_its_day_its_count_and_when_it_ran()
    {
        var ranAt = new DateTimeOffset(2026, 12, 13, 5, 30, 0, TimeSpan.Zero);

        var run = LateNoticeDay.Ran(Day, 3, ranAt);

        Assert.Equal(Day, run.Day);
        Assert.Equal(3, run.LateCount);
        Assert.Equal(ranAt, run.RanAt);
        Assert.Equal(0, LateNoticeDay.Ran(Day, 0, ranAt).LateCount);
    }

    [Fact]
    public void A_day_run_never_counts_below_zero() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LateNoticeDay.Ran(Day, -1, DateTimeOffset.UnixEpoch));
}
