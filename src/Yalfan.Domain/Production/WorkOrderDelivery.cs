using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

/// <summary>
/// The three counts of one check of pieces brought back, for the whole work order and not per
/// colour (decided 1405/09/08): good, sent back to be fixed, and rejected (cannot be fixed).
/// Each is said; nothing is assumed good (the owner's choice of the receiving flow, 2.0).
/// </summary>
public sealed record DeliveryCounts(int Accepted, int Rework, int Rejected)
{
    /// <summary>
    /// More pieces than any work order can have: no order has more than
    /// <see cref="ProductionOrder.MaxLines"/> bags of <see cref="ProductionOrder.MaxQuantity"/>
    /// pieces. Stops a runaway request, and keeps the sum of the three far from overflowing.
    /// </summary>
    public const int MaxCount = ProductionOrder.MaxQuantity * ProductionOrder.MaxLines;

    /// <summary>No piece at all: a correction that only takes a wrong check back.</summary>
    public static readonly DeliveryCounts None = new(0, 0, 0);

    /// <summary>Every piece counted in the check: brought back, whatever came of it.</summary>
    public int Total => Accepted + Rework + Rejected;

    public bool IsEmpty => Total == 0;

    /// <summary>The use case passes the counts its validator checked; one out of range is a bug.</summary>
    internal void EnsureInRange()
    {
        if (Accepted is < 0 or > MaxCount || Rework is < 0 or > MaxCount || Rejected is < 0 or > MaxCount)
        {
            throw new ArgumentOutOfRangeException(nameof(DeliveryCounts), this, $"Each count is from 0 to {MaxCount}.");
        }
    }
}

/// <summary>
/// One row of a work order's deliveries (ADR 0035): pieces brought back and checked the moment
/// they arrive, by the manager or the operator, as three counts; or a reversal, which takes a
/// wrongly typed check back with its reason. Reached only through its <see cref="WorkOrder"/>,
/// which keeps the rules.
/// <para>
/// A row is never changed or deleted (the database refuses both), because the checks are what a
/// contractor is paid for (task 2.5): a wrong check is reversed and the right counts entered, and
/// both stay visible. A reversal copies the counts it takes back, so it reads on its own, and
/// what has come back is the checks less the reversals.
/// </para>
/// </summary>
public sealed class WorkOrderDelivery : Entity
{
    /// <summary>A correction's reason is a short sentence («۱۰ تا را اشتباه سالم زدم»), not a note.</summary>
    public const int ReasonMaxLength = 200;

    private WorkOrderDelivery()
    {
    }

    private WorkOrderDelivery(Guid workOrderId, int number, DeliveryCounts counts, DateTimeOffset recordedAt, Guid? reversesId, string? reason)
    {
        WorkOrderId = workOrderId;
        Number = number;
        Accepted = counts.Accepted;
        Rework = counts.Rework;
        Rejected = counts.Rejected;
        RecordedAt = recordedAt;
        ReversesId = reversesId;
        Reason = reason;
    }

    public Guid WorkOrderId { get; private init; }

    /// <summary>
    /// The row's place in its work order, from 1, in the order the rows were written: the rework
    /// still out is counted by walking the checks in this order, and the panel reads «تحویل ۲».
    /// </summary>
    public int Number { get; private init; }

    /// <summary>Good pieces: what the contractor is paid for, at the work order's copied rate (task 2.5).</summary>
    public int Accepted { get; private init; }

    /// <summary>Pieces sent back to him to be fixed: still with him, and paid once, when they come back right.</summary>
    public int Rework { get; private init; }

    /// <summary>Pieces that cannot be fixed: not paid; a deduction for them, if any, is a separate entry (task 2.6).</summary>
    public int Rejected { get; private init; }

    /// <summary>When the row was saved: the check is made the moment the work arrives, so no day is typed.</summary>
    public DateTimeOffset RecordedAt { get; private init; }

    /// <summary>The check this row takes back, or null for a check.</summary>
    public Guid? ReversesId { get; private init; }

    /// <summary>Why the check was taken back; exactly on a reversal.</summary>
    public string? Reason { get; private init; }

    public bool IsReversal => ReversesId is not null;

    public DeliveryCounts Counts => new(Accepted, Rework, Rejected);

    internal static WorkOrderDelivery Check(Guid workOrderId, int number, DeliveryCounts counts, DateTimeOffset recordedAt) =>
        new(workOrderId, number, counts, recordedAt, reversesId: null, reason: null);

    internal static WorkOrderDelivery Reversal(WorkOrderDelivery check, int number, string reason, DateTimeOffset recordedAt) =>
        new(check.WorkOrderId, number, check.Counts, recordedAt, check.Id, reason);
}
