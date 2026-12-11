namespace Yalfan.Domain.Notifications;

/// <summary>
/// One day's run of the late messages (task 10.5b, ADR 0057): one row per workshop day it ran,
/// saved with the day's messages, so the run happens once a day even when the API starts again in
/// the middle of it, and the summary goes once a day. A day with no row had no run: the API was
/// down from 09:00 until 20:00.
/// <para>
/// Not an <see cref="Common.Entity"/>: its key is the day itself, so the database keeps a second
/// run of the same day out.
/// </para>
/// </summary>
public sealed class LateNoticeDay
{
    private LateNoticeDay()
    {
    }

    /// <summary>The workshop's day (Asia/Tehran).</summary>
    public DateOnly Day { get; private init; }

    /// <summary>When the run was saved.</summary>
    public DateTimeOffset RanAt { get; private init; }

    /// <summary>How many work orders were late that day: the summary's figure, sent only when it is not zero.</summary>
    public int LateCount { get; private init; }

    /// <summary>The run of <paramref name="day"/>, which found <paramref name="lateCount"/> work orders late.</summary>
    public static LateNoticeDay Ran(DateOnly day, int lateCount, DateTimeOffset ranAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(lateCount);
        return new LateNoticeDay { Day = day, LateCount = lateCount, RanAt = ranAt };
    }
}
