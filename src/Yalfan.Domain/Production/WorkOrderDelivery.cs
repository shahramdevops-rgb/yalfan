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
    /// <see cref="ProductionOrder.MaxLines"/> sizes of <see cref="ProductionOrder.MaxQuantity"/>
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
/// The rows a correction added (ADR 0035 point 7): the reversal that takes the wrong check back,
/// and the check of the right counts, or null when the correction only took the check back.
/// </summary>
public sealed record DeliveryCorrection(WorkOrderDelivery Reversal, WorkOrderDelivery? Check);

/// <summary>
/// One row of a work order's deliveries (ADR 0035, ADR 0036), of one <see cref="DeliveryKind"/>:
/// pieces brought back and checked the moment they arrive, by the manager or the operator, as
/// three counts; a reversal, which takes a wrongly typed check back with its reason; or pieces
/// still with the contractor taken back undone and unpaid, to move them to another contractor or
/// because the work order was a mistake and is cancelled. Reached only through its
/// <see cref="WorkOrder"/>, which keeps the rules.
/// <para>
/// A row is never changed or deleted (the database refuses both), because the checks are what a
/// contractor is paid for (task 2.5): a wrong check is reversed and the right counts entered, and
/// both stay visible. A reversal copies the counts it takes back, so it reads on its own, and
/// what has come back is the checks less the reversals.
/// </para>
/// <para>
/// Pieces taken back are rows of the same table, numbered with the checks, because the rework
/// still with him is counted by walking both in one order (ADR 0036). A take-back is never
/// reversed: its pieces are on another work order, or the work order is cancelled.
/// </para>
/// </summary>
public sealed class WorkOrderDelivery : Entity
{
    /// <summary>
    /// A reason is a short sentence («۱۰ تا را اشتباه سالم زدم», «تعداد را اشتباه نوشتم»), not a
    /// note: a correction's or a cancellation's.
    /// </summary>
    public const int ReasonMaxLength = 200;

    private WorkOrderDelivery()
    {
    }

    private WorkOrderDelivery(
        Guid workOrderId,
        int number,
        DeliveryCounts counts,
        DateTimeOffset recordedAt,
        Guid? reversesId,
        string? reason,
        int takenBack = 0,
        Guid? movedToWorkOrderId = null)
    {
        WorkOrderId = workOrderId;
        Number = number;
        Accepted = counts.Accepted;
        Rework = counts.Rework;
        Rejected = counts.Rejected;
        RecordedAt = recordedAt;
        ReversesId = reversesId;
        Reason = reason;
        TakenBack = takenBack;
        MovedToWorkOrderId = movedToWorkOrderId;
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

    /// <summary>Why the check was taken back, or why the work order was cancelled; exactly on a reversal and a cancellation.</summary>
    public string? Reason { get; private init; }

    /// <summary>
    /// The pieces taken back undone, unpaid: above zero only on a move or a cancellation, whose
    /// three counts are zero, because nothing of them was checked.
    /// </summary>
    public int TakenBack { get; private init; }

    /// <summary>The work order a move gave the pieces taken back to; null on every other row.</summary>
    public Guid? MovedToWorkOrderId { get; private init; }

    public bool IsReversal => ReversesId is not null;

    /// <summary>A move or a cancellation: pieces taken back, not brought back checked.</summary>
    public bool IsTakeBack => TakenBack > 0;

    public DeliveryKind Kind => this switch
    {
        { IsReversal: true } => DeliveryKind.Reversal,
        { IsTakeBack: true, MovedToWorkOrderId: not null } => DeliveryKind.Move,
        { IsTakeBack: true } => DeliveryKind.Cancellation,
        _ => DeliveryKind.Check,
    };

    public DeliveryCounts Counts => new(Accepted, Rework, Rejected);

    internal static WorkOrderDelivery Check(Guid workOrderId, int number, DeliveryCounts counts, DateTimeOffset recordedAt) =>
        new(workOrderId, number, counts, recordedAt, reversesId: null, reason: null);

    internal static WorkOrderDelivery Reversal(WorkOrderDelivery check, int number, string reason, DateTimeOffset recordedAt) =>
        new(check.WorkOrderId, number, check.Counts, recordedAt, check.Id, reason);

    internal static WorkOrderDelivery Move(Guid workOrderId, int number, int takenBack, Guid movedToWorkOrderId, DateTimeOffset recordedAt) =>
        new(workOrderId, number, DeliveryCounts.None, recordedAt, reversesId: null, reason: null, takenBack, movedToWorkOrderId);

    internal static WorkOrderDelivery Cancellation(Guid workOrderId, int number, int takenBack, string reason, DateTimeOffset recordedAt) =>
        new(workOrderId, number, DeliveryCounts.None, recordedAt, reversesId: null, reason, takenBack);
}
