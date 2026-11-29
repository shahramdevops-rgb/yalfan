using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

/// <summary>
/// Pieces still with a contractor taken back, unpaid (ADR 0036): moved to another contractor on a
/// new work order, or every one of them when a mistaken work order is cancelled. The roadmap's
/// check for 2.3b: the pieces taken back are given out again on the order, and neither the first
/// work order's rate nor its count changes.
/// </summary>
public class WorkOrderTakeBackTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly Guid Sewing = Guid.CreateVersion7();
    private static readonly Guid Ali = Guid.CreateVersion7();
    private static readonly Guid Reza = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 11, 29);
    private static readonly DateOnly Due = Today.AddDays(7);
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 9, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(3);
    private static readonly Money CardRate = Money.Rial(1_000_000);
    private static readonly Money RezasRate = Money.Rial(1_200_000);

    private static readonly AgreedRate AtModelRate = new(RateKind.Model, CardRate);

    /// <summary>An open order of 250 bags, its outside part «تنه» with a rate, and 100 of them given to Ali.</summary>
    private static Job NewJob(int quantity = 100)
    {
        var order = ProductionOrder.Open(3, Model, [new(Guid.CreateVersion7(), 250)], null, Today, Now).Value;
        var part = ProductPart.Add([], Model, "تنه", PartPlace.Outside, Sewing).Value;
        var rate = PieceRate.Create(part, CardRate, new DateOnly(2026, 1, 1), Now.AddDays(-30)).Value;
        var workOrder = order.IssueWork(12, part, [], rate, Ali, quantity, AtModelRate, Due, Today, Now).Value;
        return new Job(order, part, rate, workOrder);
    }

    private static DeliveryCounts Counts(int accepted, int rework = 0, int rejected = 0) => new(accepted, rework, rejected);

    private static void Deliver(WorkOrder workOrder, DeliveryCounts counts) =>
        Assert.True(workOrder.RecordDelivery(workOrder.Revision, counts, Now).IsSuccess);

    private static Result<WorkOrder> Move(
        Job job,
        int quantity,
        Guid? to = null,
        AgreedRate? rate = null,
        int? revision = null,
        DateOnly? dueOn = null,
        WorkOrder? from = null,
        IReadOnlyCollection<WorkOrder>? issued = null)
    {
        from ??= job.WorkOrder;
        return job.Order.MoveWork(
            13,
            from,
            revision ?? from.Revision,
            job.Part,
            issued ?? [job.WorkOrder],
            job.Rate,
            to ?? Reza,
            quantity,
            rate ?? AtModelRate,
            dueOn ?? Due,
            Today,
            Later);
    }

    [Fact]
    public void A_move_takes_pieces_back_unpaid_and_gives_them_to_another_on_a_new_work_order()
    {
        var job = NewJob();
        var first = job.WorkOrder;
        var orderRevision = job.Order.Revision;

        var moved = Move(job, 30, rate: new(RateKind.Other, RezasRate), dueOn: Today.AddDays(3)).Value;

        // The first keeps what it was issued with; only a row and its revision are added.
        Assert.Equal(100, first.Quantity);
        Assert.Equal(CardRate, first.Rate);
        Assert.Equal(2, first.Revision);
        Assert.Equal(30, first.TakenBack);
        Assert.Equal(70, first.Given);
        Assert.Equal(70, first.Outstanding);
        Assert.Equal(0, first.Accepted);
        Assert.False(first.IsCancelled);
        var row = Assert.Single(first.Deliveries);
        Assert.Equal(DeliveryKind.Move, row.Kind);
        Assert.Equal(1, row.Number);
        Assert.Equal(30, row.TakenBack);
        Assert.Equal(DeliveryCounts.None, row.Counts);
        Assert.Equal(moved.Id, row.MovedToWorkOrderId);
        Assert.Null(row.Reason);
        Assert.Equal(Later, row.RecordedAt);

        // The second is a work order of its own, at the rate agreed for him.
        Assert.Equal(13, moved.Number);
        Assert.Equal(job.Order.Id, moved.ProductionOrderId);
        Assert.Equal(job.Part.Id, moved.PartId);
        Assert.Equal(Reza, moved.ContractorId);
        Assert.Equal(30, moved.Quantity);
        Assert.Equal(RezasRate, moved.Rate);
        Assert.Equal(CardRate, moved.ModelRate);
        Assert.Equal(Later, moved.IssuedAt);
        Assert.Equal(Today.AddDays(3), moved.DueOn);
        Assert.Equal(1, moved.Revision);

        // Issuing raises the order's revision, and the pieces left are as before: given out again.
        Assert.Equal(orderRevision + 1, job.Order.Revision);
        Assert.Equal(150, job.Order.PiecesLeft(job.Part, [first, moved]));
    }

    [Fact]
    public void Pieces_taken_back_are_given_out_again_on_the_order()
    {
        var job = NewJob(250);
        Assert.Equal(0, job.Order.PiecesLeft(job.Part, [job.WorkOrder]));

        Assert.True(job.WorkOrder.Cancel(1, "تعداد را اشتباه نوشتم", Later).IsSuccess);

        Assert.Equal(250, job.Order.PiecesLeft(job.Part, [job.WorkOrder]));
        var again = job.Order.IssueWork(14, job.Part, [job.WorkOrder], job.Rate, Ali, 250, AtModelRate, Due, Today, Now);
        Assert.True(again.IsSuccess);
        Assert.Equal(0, job.Order.PiecesLeft(job.Part, [job.WorkOrder, again.Value]));
    }

    [Fact]
    public void Every_piece_still_with_him_may_be_moved_and_the_moved_ones_may_move_on()
    {
        var job = NewJob();
        Deliver(job.WorkOrder, Counts(60));

        var toReza = Move(job, 40).Value;
        Assert.Equal(0, job.WorkOrder.Outstanding);
        Assert.Equal(60, job.WorkOrder.Accepted);

        // The moved pieces are his now, and may be moved on: never back to the one who has them.
        var sameMan = Move(job, 10, to: Reza, from: toReza, issued: [job.WorkOrder, toReza]);
        Assert.Equal(ProductionErrors.MoveSameContractor, sameMan.Error);
        var backToAli = Move(job, 10, to: Ali, from: toReza, issued: [job.WorkOrder, toReza]).Value;
        Assert.Equal(30, toReza.Outstanding);
        Assert.Equal(10, backToAli.Quantity);
        Assert.Equal(150, job.Order.PiecesLeft(job.Part, [job.WorkOrder, toReza, backToAli]));
    }

    [Fact]
    public void The_untouched_pieces_are_taken_back_first_and_the_rework_stays_with_him()
    {
        // Given 100; 80 back: 70 good, 10 for rework. Thirty are with him, ten of them rework.
        var job = NewJob();
        var workOrder = job.WorkOrder;
        Deliver(workOrder, Counts(70, 10));

        // Fifteen moved: the untouched ones; his rework stays with him (decided on the plan of 2.3b).
        Move(job, 15);
        Assert.Equal(15, workOrder.Outstanding);
        Assert.Equal(10, workOrder.ReworkOutstanding);

        // Ten more: only five untouched were left, so five rework pieces go too and lose their mark.
        Move(job, 10, issued: [workOrder]);
        Assert.Equal(5, workOrder.Outstanding);
        Assert.Equal(5, workOrder.ReworkOutstanding);

        // The five fixed ones come back good: nothing is left with him.
        Deliver(workOrder, Counts(5));
        Assert.Equal(0, workOrder.Outstanding);
        Assert.Equal(0, workOrder.ReworkOutstanding);
        Assert.Equal(75, workOrder.Accepted);
        Assert.Equal(25, workOrder.TakenBack);
    }

    [Fact]
    public void Rework_moved_with_the_rest_loses_its_mark_and_is_recounted_when_an_earlier_check_is_taken_back()
    {
        var job = NewJob();
        var workOrder = job.WorkOrder;
        Deliver(workOrder, Counts(0, 10));

        // All of it moved, the ten rework pieces with it: nothing of his is left to fix.
        Move(job, 100);
        Assert.Equal(0, workOrder.Outstanding);
        Assert.Equal(0, workOrder.ReworkOutstanding);

        // The check was wrong: ten came back good, not for rework. They were never with him to move.
        var other = NewJob();
        Deliver(other.WorkOrder, Counts(0, 10));
        Move(other, 85);
        Assert.Equal(15, other.WorkOrder.Outstanding);
        Assert.Equal(10, other.WorkOrder.ReworkOutstanding);
        var wrong = other.WorkOrder.Deliveries[0].Id;
        Assert.True(other.WorkOrder.CorrectDelivery(other.WorkOrder.Revision, wrong, "سالم بودند", Counts(10), Later).IsSuccess);
        Assert.Equal(10, other.WorkOrder.Accepted);
        Assert.Equal(5, other.WorkOrder.Outstanding);
        Assert.Equal(0, other.WorkOrder.ReworkOutstanding);
    }

    [Fact]
    public void A_move_is_refused_by_its_code_and_changes_nothing()
    {
        var job = NewJob();
        Deliver(job.WorkOrder, Counts(70, 10));

        Assert.Equal(ProductionErrors.WorkOrderChanged, Move(job, 5, revision: 1).Error);
        Assert.Equal(ProductionErrors.WorkQuantityInvalid, Move(job, 0).Error);
        Assert.Equal(ProductionErrors.TakeBackOverOutstanding, Move(job, 31).Error);
        Assert.Equal(ProductionErrors.MoveSameContractor, Move(job, 5, to: Ali).Error);
        Assert.Equal(ProductionErrors.RateChanged, Move(job, 5, rate: new(RateKind.Model, RezasRate)).Error);
        Assert.Equal(ProductionErrors.RateNotPositive, Move(job, 5, rate: new(RateKind.Other, Money.Rial(0))).Error);
        Assert.Equal(ProductionErrors.DueDatePast, Move(job, 5, dueOn: Today.AddDays(-1)).Error);

        job.Part.Deactivate();
        Assert.Equal(ProductionErrors.PartInactive, Move(job, 5).Error);

        var closed = NewJob();
        Assert.True(closed.Order.Close(closed.Order.Revision, Now).IsSuccess);
        Assert.Equal(ProductionErrors.OrderClosed, Move(closed, 5).Error);

        // Nothing refused left a trace on the work order or the order.
        Assert.Equal(2, job.WorkOrder.Revision);
        Assert.Single(job.WorkOrder.Deliveries);
        Assert.Equal(30, job.WorkOrder.Outstanding);
        Assert.Equal(2, job.Order.Revision);
    }

    [Fact]
    public void A_move_from_another_order_or_part_is_a_bug_in_the_caller()
    {
        var job = NewJob();
        var other = NewJob();

        Assert.Throws<ArgumentException>(() => Move(job, 5, from: other.WorkOrder));
    }

    [Fact]
    public void A_mistaken_work_order_is_cancelled_with_every_piece_taken_back_and_takes_nothing_more()
    {
        var job = NewJob();
        var workOrder = job.WorkOrder;

        Assert.True(workOrder.Cancel(1, "  پیمانکار را اشتباه زدم ", Later).IsSuccess);

        Assert.True(workOrder.IsCancelled);
        Assert.Equal(2, workOrder.Revision);
        Assert.Equal(100, workOrder.Quantity);
        Assert.Equal(CardRate, workOrder.Rate);
        Assert.Equal(100, workOrder.TakenBack);
        Assert.Equal(0, workOrder.Outstanding);
        var row = Assert.Single(workOrder.Deliveries);
        Assert.Equal(DeliveryKind.Cancellation, row.Kind);
        Assert.Equal(100, row.TakenBack);
        Assert.Null(row.MovedToWorkOrderId);
        Assert.Equal("پیمانکار را اشتباه زدم", row.Reason);
        Assert.Equal(Later, row.RecordedAt);

        Assert.Equal(ProductionErrors.WorkOrderCancelled, workOrder.RecordDelivery(2, Counts(1), Now).Error);
        Assert.Equal(ProductionErrors.WorkOrderCancelled, workOrder.Cancel(2, "دوباره", Now).Error);
        Assert.Equal(ProductionErrors.WorkOrderCancelled, workOrder.CorrectDelivery(2, row.Id, "دلیل", Counts(1), Now).Error);
        Assert.Equal(ProductionErrors.WorkOrderCancelled, Move(job, 1).Error);
        Assert.Equal(2, workOrder.Revision);
        Assert.Single(workOrder.Deliveries);
    }

    [Fact]
    public void A_work_order_is_cancelled_only_while_none_of_its_pieces_has_come_back()
    {
        // A check that stands: he is owed for it, so the rest is moved instead.
        var delivered = NewJob();
        Deliver(delivered.WorkOrder, Counts(0, 1));
        Assert.Equal(ProductionErrors.WorkOrderDelivered, delivered.WorkOrder.Cancel(2, "دلیل", Now).Error);

        // A check taken back stands no more.
        var reversed = NewJob();
        Deliver(reversed.WorkOrder, Counts(20));
        var check = reversed.WorkOrder.Deliveries[0].Id;
        Assert.True(reversed.WorkOrder.CorrectDelivery(2, check, "مال برگه‌ی دیگری بود", DeliveryCounts.None, Now).IsSuccess);
        Assert.True(reversed.WorkOrder.Cancel(3, "دلیل", Later).IsSuccess);
        Assert.Equal(100, reversed.WorkOrder.TakenBack);
    }

    [Fact]
    public void A_cancellation_after_a_move_takes_back_only_the_rest()
    {
        var job = NewJob();
        var moved = Move(job, 30).Value;

        Assert.True(job.WorkOrder.Cancel(2, "دلیل", Later).IsSuccess);
        Assert.Equal(100, job.WorkOrder.TakenBack);
        Assert.Equal(70, job.WorkOrder.Deliveries[1].TakenBack);
        Assert.Equal(220, job.Order.PiecesLeft(job.Part, [job.WorkOrder, moved]));

        // Everything moved: nothing is left to cancel.
        var allMoved = NewJob();
        Move(allMoved, 100);
        Assert.Equal(ProductionErrors.NothingOutstanding, allMoved.WorkOrder.Cancel(2, "دلیل", Now).Error);
    }

    [Fact]
    public void A_cancellation_says_why_from_the_page_it_was_typed_on()
    {
        var workOrder = NewJob().WorkOrder;

        Assert.Equal(ProductionErrors.WorkOrderChanged, workOrder.Cancel(2, "دلیل", Now).Error);
        Assert.Equal(ProductionErrors.ReasonRequired, workOrder.Cancel(1, "   ", Now).Error);
        Assert.Equal(ProductionErrors.ReasonRequired, workOrder.Cancel(1, null, Now).Error);
        Assert.Equal(ProductionErrors.ReasonTooLong, workOrder.Cancel(1, new string('ب', WorkOrderDelivery.ReasonMaxLength + 1), Now).Error);
        Assert.Empty(workOrder.Deliveries);
        Assert.Equal(1, workOrder.Revision);
    }

    [Fact]
    public void Pieces_taken_back_are_no_check_to_correct()
    {
        var job = NewJob();
        Move(job, 30);
        var takeBack = job.WorkOrder.Deliveries[0].Id;

        Assert.Equal(ProductionErrors.DeliveryNotFound, job.WorkOrder.CorrectDelivery(2, takeBack, "دلیل", Counts(1), Now).Error);
    }

    /// <summary>An order, its outside part with the rate in force, and a work order of it given to Ali.</summary>
    private sealed record Job(ProductionOrder Order, ProductPart Part, PieceRate Rate, WorkOrder WorkOrder);
}
