using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

/// <summary>
/// A work order closed into a settlement (task 2.7, ADR 0040): only when nothing is still with
/// the contractor, rework included, and something came back; and once settled it takes no change
/// at all. The roadmap's check: a settled work order cannot be changed, only made right in the
/// account.
/// </summary>
public class WorkOrderSettleTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly Guid Ali = Guid.CreateVersion7();
    private static readonly Guid Reza = Guid.CreateVersion7();
    private static readonly Guid Settlement = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 30, 0, TimeSpan.Zero);
    private static readonly Money CardRate = Money.Rial(1_000_000);
    private static readonly AgreedRate AtModelRate = new(RateKind.Model, CardRate);

    private static DeliveryCounts Counts(int accepted, int rework = 0, int rejected = 0) => new(accepted, rework, rejected);

    [Fact]
    public void A_work_order_with_nothing_out_is_settled_and_its_revision_raised()
    {
        var job = NewJob(100);
        Deliver(job.WorkOrder, Counts(92, rejected: 8));
        Assert.True(job.WorkOrder.IsSettleable);

        var settled = job.WorkOrder.Settle(2, Settlement);

        Assert.True(settled.IsSuccess);
        Assert.Equal(Settlement, job.WorkOrder.SettlementId);
        Assert.True(job.WorkOrder.IsSettled);
        Assert.False(job.WorkOrder.IsSettleable);
        Assert.Equal(3, job.WorkOrder.Revision);

        // Nothing it counts changes: only its settlement and its revision.
        Assert.Equal(92, job.WorkOrder.Accepted);
        Assert.Equal(8, job.WorkOrder.Rejected);
        Assert.Equal(0, job.WorkOrder.Outstanding);
        Assert.Single(job.WorkOrder.Deliveries);
    }

    [Fact]
    public void A_work_order_whose_pieces_all_came_back_rejected_is_settled_too()
    {
        var job = NewJob(10);
        Deliver(job.WorkOrder, Counts(0, rejected: 10));

        Assert.True(job.WorkOrder.Settle(2, Settlement).IsSuccess);
    }

    [Fact]
    public void A_work_order_with_pieces_still_with_him_is_not_settled_rework_included()
    {
        var job = NewJob(10);
        Assert.Equal(ProductionErrors.WorkOrderOutstanding, job.WorkOrder.CheckSettle(1).Error);

        Deliver(job.WorkOrder, Counts(8, rework: 2));
        Assert.False(job.WorkOrder.IsSettleable);
        Assert.Equal(ProductionErrors.WorkOrderOutstanding, job.WorkOrder.Settle(2, Settlement).Error);
        Assert.Null(job.WorkOrder.SettlementId);
        Assert.Equal(2, job.WorkOrder.Revision);

        // The two fixed pieces come back good: now nothing is out.
        Deliver(job.WorkOrder, Counts(2));
        Assert.True(job.WorkOrder.Settle(3, Settlement).IsSuccess);
    }

    [Fact]
    public void A_work_order_whose_every_piece_was_moved_before_any_came_back_holds_nothing_to_settle()
    {
        var job = NewJob(10);
        Assert.True(job.Order.MoveWork(13, job.WorkOrder, 1, job.Part, [job.WorkOrder], job.Rate, Reza, 10, AtModelRate, Today.AddDays(7), Today, Now).IsSuccess);

        Assert.Equal(0, job.WorkOrder.Outstanding);
        Assert.False(job.WorkOrder.IsSettleable);
        Assert.Equal(ProductionErrors.NothingCameBack, job.WorkOrder.Settle(2, Settlement).Error);
    }

    [Fact]
    public void A_work_order_some_of_whose_pieces_were_moved_is_settled_for_those_that_came_back()
    {
        var job = NewJob(10);
        Deliver(job.WorkOrder, Counts(6));
        Assert.True(job.Order.MoveWork(13, job.WorkOrder, 2, job.Part, [job.WorkOrder], job.Rate, Reza, 4, AtModelRate, Today.AddDays(7), Today, Now).IsSuccess);

        Assert.True(job.WorkOrder.Settle(3, Settlement).IsSuccess);
    }

    [Fact]
    public void A_cancelled_work_order_is_not_settled()
    {
        var job = NewJob(10);
        Assert.True(job.WorkOrder.Cancel(1, "اشتباه صادر شد", Now).IsSuccess);

        Assert.Equal(ProductionErrors.WorkOrderCancelled, job.WorkOrder.Settle(2, Settlement).Error);
    }

    [Fact]
    public void A_page_that_did_not_see_the_last_change_settles_nothing()
    {
        var job = NewJob(10);
        Deliver(job.WorkOrder, Counts(10));

        Assert.Equal(ProductionErrors.WorkOrderChanged, job.WorkOrder.Settle(1, Settlement).Error);
        Assert.Null(job.WorkOrder.SettlementId);
    }

    [Fact]
    public void A_settled_work_order_takes_no_delivery_correction_move_cancellation_or_second_settlement()
    {
        var job = NewJob(10);
        Deliver(job.WorkOrder, Counts(10));
        var check = job.WorkOrder.Deliveries.Single();
        Assert.True(job.WorkOrder.Settle(2, Settlement).IsSuccess);

        Assert.Equal(ProductionErrors.WorkOrderSettled, job.WorkOrder.RecordDelivery(3, Counts(1), Now).Error);
        Assert.Equal(ProductionErrors.WorkOrderSettled, job.WorkOrder.CorrectDelivery(3, check.Id, "۲ تا خراب بود", Counts(8, rejected: 2), Now).Error);
        Assert.Equal(ProductionErrors.WorkOrderSettled, job.WorkOrder.Cancel(3, "اشتباه", Now).Error);
        Assert.Equal(
            ProductionErrors.WorkOrderSettled,
            job.Order.MoveWork(13, job.WorkOrder, 3, job.Part, [job.WorkOrder], job.Rate, Reza, 1, AtModelRate, Today.AddDays(7), Today, Now).Error);
        Assert.Equal(ProductionErrors.WorkOrderSettled, job.WorkOrder.Settle(3, Guid.CreateVersion7()).Error);

        // Nothing of it changed: its rows, its settlement and its revision are as they were.
        Assert.Single(job.WorkOrder.Deliveries);
        Assert.Equal(Settlement, job.WorkOrder.SettlementId);
        Assert.Equal(3, job.WorkOrder.Revision);
    }

    [Fact]
    public void A_settlement_with_no_id_is_a_bug()
    {
        var job = NewJob(10);
        Deliver(job.WorkOrder, Counts(10));

        Assert.Throws<ArgumentException>(() => job.WorkOrder.Settle(2, Guid.Empty));
    }

    /// <summary>An open order of 250 bags, its outside part «تنه» with a rate, and <paramref name="quantity"/> of them given to Ali.</summary>
    private static Job NewJob(int quantity)
    {
        var order = ProductionOrder.Open(3, Model, [new(Guid.CreateVersion7(), 250)], null, Today, Now).Value;
        var part = ProductPart.Add([], Model, "تنه", PartPlace.Outside, Guid.CreateVersion7()).Value;
        var rate = PieceRate.Create(part, CardRate, new DateOnly(2026, 1, 1), Now.AddDays(-30)).Value;
        var workOrder = order.IssueWork(12, part, [], rate, Ali, quantity, AtModelRate, Today.AddDays(7), Today, Now).Value;
        return new Job(order, part, rate, workOrder);
    }

    private static void Deliver(WorkOrder workOrder, DeliveryCounts counts) =>
        Assert.True(workOrder.RecordDelivery(workOrder.Revision, counts, Now).IsSuccess);

    private sealed record Job(ProductionOrder Order, ProductPart Part, PieceRate Rate, WorkOrder WorkOrder);
}
