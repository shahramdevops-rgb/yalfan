namespace Yalfan.Domain.Notifications;

/// <summary>
/// A work order the day's run of the late messages found late (task 10.5b, ADR 0057): one row per
/// work order, ever, so its contractor is told once, whatever happens to it later (`docs/design/
/// sms.md`). Written whether or not the message was queued: a work order found late while the
/// owner had «دیرکرد» turned off is not told once the group is on again, since a group off stops
/// only what comes after (ADR 0055); <see cref="Told"/> says which it was.
/// <para>
/// Not an <see cref="Common.Entity"/>: its key is the work order's id, so the database itself
/// keeps a second row for the same work order out.
/// </para>
/// </summary>
public sealed class LateNotice
{
    private LateNotice()
    {
    }

    /// <summary>The work order found late (Production).</summary>
    public Guid WorkOrderId { get; private init; }

    /// <summary>The workshop's day the run found it late: the day after its return day, or later.</summary>
    public DateOnly FoundOn { get; private init; }

    /// <summary>Whether its contractor's message was queued; false when «دیرکرد» was off.</summary>
    public bool Told { get; private init; }

    /// <summary>A work order found late on <paramref name="foundOn"/>, told or not.</summary>
    public static LateNotice Found(Guid workOrderId, DateOnly foundOn, bool told)
    {
        if (workOrderId == Guid.Empty)
        {
            throw new ArgumentException("A late notice names its work order.", nameof(workOrderId));
        }

        return new LateNotice { WorkOrderId = workOrderId, FoundOn = foundOn, Told = told };
    }
}
