using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

/// <summary>
/// A work order (برگه): one outside part of a production order's model, given to one contractor,
/// so many pieces for all the order's colours counted as one number, at a rate copied onto it on
/// the day it is issued, due back on a day (ADR 0003). Issued only through
/// <see cref="ProductionOrder.IssueWork"/>, whose rules (an open order, no more pieces than
/// ordered) it serves.
/// <para>
/// What it was issued with never changes: every property below but the revision is init-only,
/// there is no method that changes one, and the database refuses an UPDATE of those columns and
/// any DELETE. So changing the rate card afterwards cannot reach an issued work order, and a
/// mistaken one is not edited but taken back (task 2.3b).
/// </para>
/// <para>
/// What comes back is added as rows (ADR 0035): each delivery checked the moment it arrives, as
/// good, rework and rejected counts, and a wrong check reversed, never edited. The pieces still
/// with the contractor are counted from those rows, never stored, and never fewer than none: no
/// more pieces come back than were given out.
/// </para>
/// </summary>
public sealed class WorkOrder : Entity
{
    /// <summary>
    /// The first work order number. From 1, as on the prototype the owner chose from: the number
    /// is always written after the word «برگه‌ی», so it does not read as a quantity.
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
    /// The pieces given out, for all the order's colours together (decided 1405/09/08): if he
    /// takes 100 of mixed colours, he must bring 100 back. Never changed; pieces taken back are
    /// recorded on their own (task 2.3b).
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
    /// The work order's version, from 1, raised by every later change (a delivery, a correction),
    /// so a save from a stale page is refused (Q.13, ADR 0034 point 14). It also keeps two saves
    /// at the same moment apart: both name the same revision, so only the first is saved, and the
    /// other cannot bring back more pieces than are out (ADR 0035).
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>True when it was issued at another rate than the model's.</summary>
    public bool HasOtherRate => Rate != ModelRate;

    /// <summary>Every check and reversal, in the order they were written.</summary>
    public IReadOnlyList<WorkOrderDelivery> Deliveries => _deliveries.OrderBy(delivery => delivery.Number).ToList();

    /// <summary>The good pieces brought back, over every check not reversed: what he is paid for (task 2.5).</summary>
    public int Accepted => StandingChecks().Sum(check => check.Accepted);

    /// <summary>The pieces brought back that cannot be fixed, over every check not reversed.</summary>
    public int Rejected => StandingChecks().Sum(check => check.Rejected);

    /// <summary>
    /// The pieces still with the contractor: those given out less those that came back good or
    /// rejected. Pieces sent back for rework are among them. Counted, never stored, so it can
    /// never disagree with the rows; pieces taken back will come off it too (task 2.3b).
    /// </summary>
    public int Outstanding => Quantity - Accepted - Rejected;

    /// <summary>
    /// How many of the pieces still with him were sent back to be fixed: only a warning when he
    /// is paid (decided 1405/09/06), never a refusal. The checks are walked in order, and the
    /// pieces each one brings back are counted against the rework first (as on the prototype the
    /// owner chose from; decided on the plan of 2.3), so the operator types no fourth count.
    /// </summary>
    public int ReworkOutstanding
    {
        get
        {
            var rework = 0;
            foreach (var check in StandingChecks())
            {
                rework = rework - Math.Min(rework, check.Counts.Total) + check.Rework;
            }

            return rework;
        }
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
    /// plan of 2.3).
    /// </summary>
    public Result<WorkOrderDelivery> RecordDelivery(int revision, DeliveryCounts counts, DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(counts);
        counts.EnsureInRange();

        var current = CheckRevision(revision);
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
    /// on the plan of 2.3), which the API checks.
    /// </summary>
    public Result CorrectDelivery(int revision, Guid deliveryId, string? reason, DeliveryCounts counts, DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(counts);
        counts.EnsureInRange();

        var current = CheckRevision(revision);
        if (current.IsFailure)
        {
            return current;
        }

        var wrong = _deliveries.SingleOrDefault(delivery => delivery.Id == deliveryId);
        if (wrong is null)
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

        _deliveries.Add(WorkOrderDelivery.Reversal(wrong, NextDeliveryNumber(), trimmed, recordedAt));
        if (!counts.IsEmpty)
        {
            _deliveries.Add(WorkOrderDelivery.Check(Id, NextDeliveryNumber(), counts, recordedAt));
        }

        Revision++;
        return Result.Success();
    }

    /// <summary>The page that sent the change was showing this revision, or the change is refused.</summary>
    private Result CheckRevision(int revision) =>
        revision == Revision ? Result.Success() : ProductionErrors.WorkOrderChanged;

    private int NextDeliveryNumber() => _deliveries.Count + 1;

    /// <summary>The checks that count: every check no reversal takes back, in the order they were written.</summary>
    private IEnumerable<WorkOrderDelivery> StandingChecks() =>
        _deliveries
            .Where(delivery => !delivery.IsReversal && !IsReversed(delivery))
            .OrderBy(delivery => delivery.Number);
}
