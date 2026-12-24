using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

/// <summary>
/// A work order (برگهٔ کار): one outside part of a production order's model, given to one contractor,
/// so many pieces for all the order's sizes counted as one number, at a rate copied onto it on
/// the day it is issued, due back on a day (ADR 0003). Issued only through
/// <see cref="ProductionOrder.IssueWork"/>, whose rules (an open order, no more pieces than
/// ordered) it serves.
/// <para>
/// What it was issued with never changes: every property below but the revision is init-only,
/// there is no method that changes one, and the database refuses an UPDATE of those columns and
/// any DELETE. So changing the rate card afterwards cannot reach an issued work order, and a
/// mistaken one is not edited but cancelled (ADR 0036).
/// </para>
/// <para>
/// What comes back is added as rows (ADR 0035): each delivery checked the moment it arrives, as
/// good, rework and rejected counts, and a wrong check reversed, never edited. Pieces taken back
/// undone, to move them to another contractor or because the work order is cancelled, are rows
/// of the same kind (ADR 0036). The pieces still with the contractor are counted from those rows,
/// never stored, and never fewer than none: no more pieces come back than were given out.
/// </para>
/// <para>
/// Once finished and checked it may be settled (task 2.7, ADR 0040): it names its settlement,
/// set once and never again, and takes no change at all from then on, so a mistake found later is
/// fixed by an entry in the account with its reason.
/// </para>
/// </summary>
public sealed class WorkOrder : Entity
{
    /// <summary>
    /// The first work order number. From 1, as on the prototype the owner chose from: the number
    /// is always written after the word «برگهٔ کار», so it does not read as a quantity.
    /// </summary>
    public const int FirstNumber = 1;

    private readonly List<WorkOrderDelivery> _deliveries = [];

    private WorkOrder()
    {
    }

    internal WorkOrder(
        int number,
        Guid productionOrderId,
        Guid partId,
        Guid contractorId,
        int quantity,
        Money rate,
        Money modelRate,
        DateTimeOffset issuedAt,
        DateOnly dueOn)
    {
        Number = number;
        ProductionOrderId = productionOrderId;
        PartId = partId;
        ContractorId = contractorId;
        Quantity = quantity;
        Rate = rate;
        ModelRate = modelRate;
        IssuedAt = issuedAt;
        DueOn = dueOn;
        Revision = 1;
    }

    /// <summary>The number people read and write on the slip (1, 2, …); unique, never changes.</summary>
    public int Number { get; private init; }

    public Guid ProductionOrderId { get; private init; }

    /// <summary>One outside part of the order's model (ADR 0033); a part belongs to one model, so it names the model too.</summary>
    public Guid PartId { get; private init; }

    public Guid ContractorId { get; private init; }

    /// <summary>
    /// The pieces given out, colours and sizes not counted apart (decided 1405/09/08, ADR 0080): if
    /// he takes 100 of them mixed, he must bring 100 back. Never changed; pieces taken back are
    /// recorded on their own rows (<see cref="TakenBack"/>, ADR 0036).
    /// </summary>
    public int Quantity { get; private init; }

    /// <summary>
    /// The pay for one piece, in Rial, copied when the work order is issued: the model's rate for
    /// the part on that day, or another one the manager gave this contractor for this work order
    /// only. Pay is the accepted pieces times this rate (task 2.5), whatever the rate card says later.
    /// </summary>
    public Money Rate { get; private init; } = null!;

    /// <summary>
    /// The model's rate for the part on the day of issue, copied too, so another rate is known
    /// for what it was without reading the rate card again: a correction entered later with the
    /// same start date would change what the card says for that day.
    /// </summary>
    public Money ModelRate { get; private init; } = null!;

    public DateTimeOffset IssuedAt { get; private init; }

    /// <summary>
    /// The workshop's day by which the work should come back. The panel types it as a number of
    /// days (decided 1405/09/08); a work order not back by then is late and tells the manager.
    /// </summary>
    public DateOnly DueOn { get; private init; }

    /// <summary>
    /// The work order's version, from 1, raised by every later change (a delivery, a correction,
    /// a move, a cancellation, its settlement),
    /// so a save from a stale page is refused (Q.13, ADR 0034 point 14). It also keeps two saves
    /// at the same moment apart: both name the same revision, so only the first is saved, and the
    /// other cannot bring back more pieces than are out (ADR 0035), nor change a work order being
    /// settled (ADR 0040).
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>
    /// The settlement that closed it (task 2.7, ADR 0040), or null while it is open. Set once, by
    /// <see cref="Settle"/>, and never changed or cleared afterwards (the database refuses both).
    /// </summary>
    public Guid? SettlementId { get; private set; }

    /// <summary>Settled: it takes no delivery, correction, move or cancellation any more (ADR 0040).</summary>
    public bool IsSettled => SettlementId is not null;

    /// <summary>
    /// Whether it may be settled now (decided on the plan of 2.7): not cancelled, not settled, no
    /// piece still with him, rework included, and at least one piece back. A work order whose every
    /// piece was moved before any came back holds nothing to settle, as a cancelled one. Asks
    /// <see cref="CheckSettle"/> at its own revision, so the page's tick and the settlement keep one
    /// rule (found by the review of 2.7).
    /// </summary>
    public bool IsSettleable => CheckSettle(Revision).IsSuccess;

    /// <summary>True when it was issued at another rate than the model's.</summary>
    public bool HasOtherRate => Rate != ModelRate;

    /// <summary>Every check and reversal, in the order they were written.</summary>
    public IReadOnlyList<WorkOrderDelivery> Deliveries => _deliveries.OrderBy(delivery => delivery.Number).ToList();

    /// <summary>The good pieces brought back, over every check not reversed: what he is paid for (task 2.5).</summary>
    public int Accepted => StandingChecks().Sum(check => check.Accepted);

    /// <summary>The pieces brought back that cannot be fixed, over every check not reversed.</summary>
    public int Rejected => StandingChecks().Sum(check => check.Rejected);

    /// <summary>
    /// The pieces taken back undone and unpaid (ADR 0036): moved to another contractor, or every
    /// piece still with him when the work order was cancelled. A take-back is never reversed.
    /// </summary>
    public int TakenBack => _deliveries.Where(row => row.IsTakeBack).Sum(row => row.TakenBack);

    /// <summary>
    /// The pieces of the order this work order holds: those given out less those taken back. The
    /// order's pieces left to give out are counted from it, so pieces taken back are given out
    /// again on a new work order (ADR 0036).
    /// </summary>
    public int Given => Quantity - TakenBack;

    /// <summary>
    /// The pieces still with the contractor: those given out less those that came back good or
    /// rejected, and less those taken back. Pieces sent back for rework are among them. Counted,
    /// never stored, so it can never disagree with the rows.
    /// </summary>
    public int Outstanding => Quantity - Accepted - Rejected - TakenBack;

    /// <summary>
    /// Late on <paramref name="today"/>, the workshop's day: pieces are still with him after the
    /// day they were due back (ADR 0042). The one rule for the order's progress and for a
    /// contractor's work orders (task 2.9), so the two never disagree.
    /// </summary>
    public bool IsLateOn(DateOnly today) => Outstanding > 0 && DueOn < today;

    /// <summary>
    /// How many days late it is on <paramref name="today"/>, by <see cref="IsLateOn"/>: the days
    /// since it was due back, or zero when it is not late (task 2.11, ADR 0043). Due yesterday and
    /// still out is one day late; due today is not late yet.
    /// </summary>
    public int DaysLateOn(DateOnly today) => IsLateOn(today) ? today.DayNumber - DueOn.DayNumber : 0;

    /// <summary>
    /// Cancelled («باطل», ADR 0036): every piece still with him was taken back because it was a
    /// mistake. Read from the rows, never stored; it takes nothing more, and stays visible.
    /// </summary>
    public bool IsCancelled => _deliveries.Any(row => row.Kind == DeliveryKind.Cancellation);

    /// <summary>
    /// How many of the pieces still with him were sent back to be fixed: only a warning when he
    /// is paid (decided 1405/09/06), never a refusal. The rows that stand are walked in order. The
    /// pieces each check brings back are counted against the rework first (as on the prototype the
    /// owner chose from; decided on the plan of 2.3), so the operator types no fourth count. Pieces
    /// taken back are counted against the untouched pieces first, so the rework stays with him as
    /// long as any piece does (decided on the plan of 2.3b, as on the prototype): his own faulty
    /// pieces are his to fix; those taken back with them lose their mark (ADR 0003 question 1).
    /// </summary>
    public int ReworkOutstanding
    {
        get
        {
            var rework = 0;
            var withHim = Quantity;
            foreach (var row in StandingRows())
            {
                if (row.IsTakeBack)
                {
                    withHim -= row.TakenBack;
                    rework = Math.Min(rework, withHim);
                }
                else
                {
                    rework = rework - Math.Min(rework, row.Counts.Total) + row.Rework;
                    withHim -= row.Accepted + row.Rejected;
                }
            }

            return rework;
        }
    }

    /// <summary>
    /// What a row of this work order is worth in its contractor's account (task 2.5, ADR 0038):
    /// its good pieces × the rate copied when the work order was issued, whatever the rate card
    /// says now. A check credits it and its reversal takes the same amount back; rework and
    /// rejected pieces are worth nothing (a rework piece is paid when it comes back good, in that
    /// later check), and pieces taken back are unpaid (ADR 0036), so a take-back is worth zero.
    /// </summary>
    public Money PayFor(WorkOrderDelivery row)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (row.WorkOrderId != Id)
        {
            throw new ArgumentException("A row is paid at its own work order's rate.", nameof(row));
        }

        return Rate * row.Accepted;
    }

    /// <summary>Whether a reversal takes this row back.</summary>
    public bool IsReversed(WorkOrderDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        return _deliveries.Any(row => row.ReversesId == delivery.Id);
    }

    /// <summary>
    /// Pieces brought back and checked the moment they arrive (ADR 0035): the three counts for the
    /// whole work order, at least one piece and no more than are still with him, recorded at
    /// <paramref name="recordedAt"/>, the moment it is saved. A closed order or a switched-off
    /// contractor does not refuse it: the pieces are sewn and he is owed for them (decided on the
    /// plan of 2.3). A cancelled work order takes nothing more (ADR 0036), nor a settled one (ADR 0040).
    /// </summary>
    public Result<WorkOrderDelivery> RecordDelivery(int revision, DeliveryCounts counts, DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(counts);
        counts.EnsureInRange();

        var current = CheckChangeable(revision);
        if (current.IsFailure)
        {
            return current.Error;
        }

        if (counts.IsEmpty)
        {
            return ProductionErrors.DeliveryEmpty;
        }

        if (counts.Total > Outstanding)
        {
            return ProductionErrors.DeliveryOverOutstanding;
        }

        var check = WorkOrderDelivery.Check(Id, NextDeliveryNumber(), counts, recordedAt);
        _deliveries.Add(check);
        Revision++;
        return check;
    }

    /// <summary>
    /// A wrongly typed check corrected, never edited (ADR 0035): a reversal takes it back with its
    /// <paramref name="reason"/>, and the right <paramref name="counts"/>, when there are any, are
    /// entered as a new check in the same save, so the pieces he brought back never show as still
    /// with him. <see cref="DeliveryCounts.None"/> only takes the check back (it was typed on the
    /// wrong work order). Both rows stay visible. Only the manager and the owner correct (decided
    /// on the plan of 2.3), which the API checks. Answers the rows it added, so the use case posts
    /// what each is worth to the account in the same save (task 2.5). A settled work order refuses
    /// it: its fix is then an entry in the account with its reason (ADR 0040).
    /// </summary>
    public Result<DeliveryCorrection> CorrectDelivery(int revision, Guid deliveryId, string? reason, DeliveryCounts counts, DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(counts);
        counts.EnsureInRange();

        var current = CheckChangeable(revision);
        if (current.IsFailure)
        {
            return current.Error;
        }

        // Pieces taken back are no check: nothing of them was counted, so nothing is corrected.
        var wrong = _deliveries.SingleOrDefault(delivery => delivery.Id == deliveryId);
        if (wrong is null || wrong.IsTakeBack)
        {
            return ProductionErrors.DeliveryNotFound;
        }

        // A check is taken back once, and a reversal is never taken back: the check is entered again.
        if (wrong.IsReversal || IsReversed(wrong))
        {
            return ProductionErrors.DeliveryReversed;
        }

        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return ProductionErrors.ReasonRequired;
        }

        if (trimmed.Length > WorkOrderDelivery.ReasonMaxLength)
        {
            return ProductionErrors.ReasonTooLong;
        }

        // The pieces the wrong check counted as back are with him again until the right counts say.
        if (counts.Total > Outstanding + wrong.Accepted + wrong.Rejected)
        {
            return ProductionErrors.DeliveryOverOutstanding;
        }

        var reversal = WorkOrderDelivery.Reversal(wrong, NextDeliveryNumber(), trimmed, recordedAt);
        _deliveries.Add(reversal);
        WorkOrderDelivery? check = null;
        if (!counts.IsEmpty)
        {
            check = WorkOrderDelivery.Check(Id, NextDeliveryNumber(), counts, recordedAt);
            _deliveries.Add(check);
        }

        Revision++;
        return new DeliveryCorrection(reversal, check);
    }

    /// <summary>
    /// A mistaken work order (a wrong count, contractor or rate) cancelled («باطل», ADR 0003
    /// question 2, ADR 0036), never edited: every piece still with him is taken back, unpaid, in
    /// one row with the <paramref name="reason"/>, and the work order stays visible as cancelled;
    /// the right one is then issued. Only while none of its pieces has come back, that is no check
    /// stands: once one does, he is owed for it, and the rest is moved instead. Pieces moved
    /// before stay on the work orders they went to. A closed order does not refuse it, because it
    /// gives nothing out (decided on the plan of 2.3b).
    /// </summary>
    public Result Cancel(int revision, string? reason, DateTimeOffset cancelledAt)
    {
        var current = CheckChangeable(revision);
        if (current.IsFailure)
        {
            return current;
        }

        if (StandingChecks().Any())
        {
            return ProductionErrors.WorkOrderDelivered;
        }

        if (Outstanding == 0)
        {
            return ProductionErrors.NothingOutstanding;
        }

        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return ProductionErrors.ReasonRequired;
        }

        if (trimmed.Length > WorkOrderDelivery.ReasonMaxLength)
        {
            return ProductionErrors.ReasonTooLong;
        }

        _deliveries.Add(WorkOrderDelivery.Cancellation(Id, NextDeliveryNumber(), Outstanding, trimmed, cancelledAt));
        Revision++;
        return Result.Success();
    }

    /// <summary>
    /// Whether <paramref name="quantity"/> pieces still with him may be taken back to move them to
    /// another contractor (ADR 0036): from the page that showed this revision, from a work order
    /// not cancelled, at least one piece and no more than are still with him, rework included.
    /// Asked by <see cref="ProductionOrder.MoveWork"/> before it changes anything.
    /// </summary>
    internal Result CheckTakeBack(int revision, int quantity)
    {
        var current = CheckChangeable(revision);
        if (current.IsFailure)
        {
            return current;
        }

        if (quantity < 1)
        {
            return ProductionErrors.WorkQuantityInvalid;
        }

        return quantity > Outstanding ? ProductionErrors.TakeBackOverOutstanding : Result.Success();
    }

    /// <summary>
    /// Takes <paramref name="quantity"/> pieces back, unpaid, to the work order
    /// <paramref name="movedToWorkOrderId"/> issued for them in the same save (ADR 0036). Neither
    /// this work order's count nor its rate changes; only its rows and its revision.
    /// <see cref="CheckTakeBack"/> was asked first, so a take-back it would refuse is a bug.
    /// </summary>
    internal WorkOrderDelivery TakeBack(int quantity, Guid movedToWorkOrderId, DateTimeOffset movedAt)
    {
        if (IsCancelled || IsSettled || quantity < 1 || quantity > Outstanding || movedToWorkOrderId == Guid.Empty || movedToWorkOrderId == Id)
        {
            throw new InvalidOperationException("A take-back the checks would refuse: they were not asked first.");
        }

        var row = WorkOrderDelivery.Move(Id, NextDeliveryNumber(), quantity, movedToWorkOrderId, movedAt);
        _deliveries.Add(row);
        Revision++;
        return row;
    }

    /// <summary>
    /// Whether it may be settled from the page that showed <paramref name="revision"/> (ADR 0040):
    /// not cancelled, not settled, no piece still with him, rework included, because a settled work
    /// order cannot change and a fixed piece would still have to be paid on it; and at least one
    /// piece back, or there is nothing to settle. Asked for every work order before a settlement
    /// number is taken, so a refused settlement rarely uses one up.
    /// </summary>
    public Result CheckSettle(int revision)
    {
        var current = CheckChangeable(revision);
        if (current.IsFailure)
        {
            return current;
        }

        if (Outstanding > 0)
        {
            return ProductionErrors.WorkOrderOutstanding;
        }

        return Accepted + Rejected == 0 ? ProductionErrors.NothingCameBack : Result.Success();
    }

    /// <summary>
    /// Whether a credit in his account may name it (task 2.7b, ADR 0041): when it paid him too
    /// little, good pieces typed as rejected or the wrong rate copied, settled or not. Not a
    /// cancelled one, which paid nothing and never will; and not one with no piece back yet, which
    /// has paid nothing to be short of (while no check stands, its wrong rate is fixed by cancelling
    /// it and issuing it again, ADR 0036). Nothing on the work order changes, so no revision is asked.
    /// </summary>
    public Result CheckCredit()
    {
        if (IsCancelled)
        {
            return ProductionErrors.WorkOrderCancelled;
        }

        return Accepted + Rejected == 0 ? ProductionErrors.NothingCameBack : Result.Success();
    }

    /// <summary>
    /// Closes it into the settlement <paramref name="settlementId"/>, saved in the same save
    /// (ADR 0040): it names the settlement and raises its revision, so a correction or a second
    /// settlement loaded before this one is refused when it is saved. Nothing else changes, and
    /// nothing is written to the account: its pay was posted check by check (task 2.5).
    /// </summary>
    public Result Settle(int revision, Guid settlementId)
    {
        if (settlementId == Guid.Empty)
        {
            throw new ArgumentException("A work order is settled into a settlement.", nameof(settlementId));
        }

        var settleable = CheckSettle(revision);
        if (settleable.IsFailure)
        {
            return settleable;
        }

        SettlementId = settlementId;
        Revision++;
        return Result.Success();
    }

    /// <summary>
    /// A change is made from the page that showed this revision, or refused; a cancelled work
    /// order takes no change at all (ADR 0036), and neither does a settled one (ADR 0040).
    /// </summary>
    private Result CheckChangeable(int revision)
    {
        if (revision != Revision)
        {
            return ProductionErrors.WorkOrderChanged;
        }

        if (IsCancelled)
        {
            return ProductionErrors.WorkOrderCancelled;
        }

        return IsSettled ? ProductionErrors.WorkOrderSettled : Result.Success();
    }

    private int NextDeliveryNumber() => _deliveries.Count + 1;

    /// <summary>The checks that count: every check no reversal takes back, in the order they were written.</summary>
    private IEnumerable<WorkOrderDelivery> StandingChecks() =>
        StandingRows().Where(row => !row.IsTakeBack);

    /// <summary>
    /// The rows that count, in the order they were written: every check no reversal takes back,
    /// and every take-back, which is never reversed.
    /// </summary>
    private IEnumerable<WorkOrderDelivery> StandingRows() =>
        _deliveries
            .Where(row => !row.IsReversal && !IsReversed(row))
            .OrderBy(row => row.Number);
}
