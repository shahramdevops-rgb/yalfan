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
/// </summary>
public sealed class WorkOrder : Entity
{
    /// <summary>
    /// The first work order number. From 1, as on the prototype the owner chose from: the number
    /// is always written after the word «برگه‌ی», so it does not read as a quantity.
    /// </summary>
    public const int FirstNumber = 1;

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
    /// The work order's version, from 1, raised by every later change (deliveries, task 2.3), so
    /// a save from a stale page is refused (Q.13, ADR 0034 point 14).
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>True when it was issued at another rate than the model's.</summary>
    public bool HasOtherRate => Rate != ModelRate;
}
