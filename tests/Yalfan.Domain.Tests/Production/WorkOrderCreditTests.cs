using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

/// <summary>
/// Which work order a credit in the account may name (task 2.7b, ADR 0041): one that paid him too
/// little, settled or not, so not a cancelled one and not one with no piece back yet. Asking
/// changes nothing on the work order.
/// </summary>
public class WorkOrderCreditTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly Guid Ali = Guid.CreateVersion7();
    private static readonly Guid Reza = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);
    private static readonly Money CardRate = Money.Rial(1_000_000);
    private static readonly AgreedRate AtModelRate = new(RateKind.Model, CardRate);

    private static DeliveryCounts Counts(int accepted, int rework = 0, int rejected = 0) => new(accepted, rework, rejected);

    [Fact]
    public void A_settled_work_order_may_be_credited_and_asking_changes_nothing()
    {
        var job = NewJob(100);
        Deliver(job.WorkOrder, Counts(90, rejected: 10));
        Assert.True(job.WorkOrder.Settle(2, Guid.CreateVersion7()).IsSuccess);

        Assert.True(job.WorkOrder.CheckCredit().IsSuccess);
        Assert.Equal(3, job.WorkOrder.Revision);
        Assert.Single(job.WorkOrder.Deliveries);
    }

    [Fact]
    public void A_work_order_not_settled_may_be_credited_once_a_piece_came_back_good_or_rejected()
    {
        var job = NewJob(10);
        Deliver(job.WorkOrder, Counts(4, rework: 2));
        Assert.True(job.WorkOrder.CheckCredit().IsSuccess);

        // Good pieces typed as rejected: nothing paid, and still a credit's to make right.
        var rejected = NewJob(10);
        Deliver(rejected.WorkOrder, Counts(0, rejected: 10));
        Assert.True(rejected.WorkOrder.CheckCredit().IsSuccess);
    }

    [Fact]
    public void A_work_order_with_no_piece_back_has_paid_nothing_to_be_short_of()
    {
        var job = NewJob(10);
        Assert.Equal(ProductionErrors.NothingCameBack, job.WorkOrder.CheckCredit().Error);

        // Pieces sent back to be fixed are not back yet.
        Deliver(job.WorkOrder, Counts(0, rework: 3));
        Assert.Equal(ProductionErrors.NothingCameBack, job.WorkOrder.CheckCredit().Error);

        // Every piece moved before any came back.
        var moved = NewJob(10);
        Assert.True(moved.Order.MoveWork(13, moved.WorkOrder, 1, moved.Part, [moved.WorkOrder], moved.Rate, Reza, 10, AtModelRate, Today.AddDays(7), Today, Now).IsSuccess);
        Assert.Equal(ProductionErrors.NothingCameBack, moved.WorkOrder.CheckCredit().Error);
    }

    [Fact]
    public void A_cancelled_work_order_paid_nothing_and_never_will()
    {
        var job = NewJob(10);
        Assert.True(job.WorkOrder.Cancel(1, "اشتباه صادر شد", Now).IsSuccess);

        Assert.Equal(ProductionErrors.WorkOrderCancelled, job.WorkOrder.CheckCredit().Error);
    }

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
