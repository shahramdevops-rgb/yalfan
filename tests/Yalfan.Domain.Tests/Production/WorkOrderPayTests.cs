using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

/// <summary>
/// What a work order's rows are worth in its contractor's account (task 2.5, ADR 0038): good
/// pieces × the rate copied on issue. Rework is paid once, when it comes back good; rejected
/// pieces and pieces taken back are not paid.
/// </summary>
public class WorkOrderPayTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(3);
    private static readonly Money CardRate = Money.Rial(120_000);

    /// <summary>A work order of <paramref name="quantity"/> pieces at <paramref name="rate"/> (the model's rate when null), at revision 1.</summary>
    private static WorkOrder Issued(int quantity = 100, Money? rate = null)
    {
        var order = ProductionOrder.Open(3, Model, [new(Guid.CreateVersion7(), 250)], null, Today, Now).Value;
        var part = ProductPart.Add([], Model, "تنه", PartPlace.Outside, Guid.CreateVersion7()).Value;
        var card = PieceRate.Create(part, CardRate, new DateOnly(2026, 1, 1), Now.AddDays(-30)).Value;
        var agreed = rate is null ? new AgreedRate(RateKind.Model, CardRate) : new AgreedRate(RateKind.Other, rate);
        return order.IssueWork(12, part, [], card, Guid.CreateVersion7(), quantity, agreed, Today.AddDays(7), Today, Now).Value;
    }

    private static WorkOrderDelivery Deliver(WorkOrder workOrder, int accepted, int rework = 0, int rejected = 0) =>
        workOrder.RecordDelivery(workOrder.Revision, new DeliveryCounts(accepted, rework, rejected), Now).Value;

    [Fact]
    public void The_sample_of_the_roadmap_100_issued_92_good_pays_92_pieces()
    {
        var workOrder = Issued(100);

        // 92 good, 5 sent back to be fixed, 3 beyond repair.
        var first = Deliver(workOrder, 92, 5, 3);
        Assert.Equal(Money.Rial(11_040_000), workOrder.PayFor(first));

        // The five fixed pieces come back good: paid now, once.
        var fixedOnes = Deliver(workOrder, 5);
        Assert.Equal(Money.Rial(600_000), workOrder.PayFor(fixedOnes));

        Assert.Equal(Money.Rial(11_640_000), workOrder.PayFor(first) + workOrder.PayFor(fixedOnes));
        Assert.Equal(97, workOrder.Accepted);
        Assert.Equal(3, workOrder.Rejected);
        Assert.Equal(0, workOrder.Outstanding);
    }

    [Fact]
    public void A_check_with_no_good_piece_is_worth_nothing()
    {
        var workOrder = Issued(100);

        Assert.Equal(Money.Rial(0), workOrder.PayFor(Deliver(workOrder, 0, 10, 2)));
    }

    [Fact]
    public void Another_rate_given_to_this_contractor_is_what_he_is_paid()
    {
        var workOrder = Issued(100, Money.Rial(150_000));

        Assert.Equal(Money.Rial(1_500_000), workOrder.PayFor(Deliver(workOrder, 10)));
    }

    [Fact]
    public void A_correction_answers_its_rows_and_the_reversal_is_worth_the_check_it_takes_back()
    {
        var workOrder = Issued(100);
        var wrong = Deliver(workOrder, 80);

        var corrected = workOrder.CorrectDelivery(2, wrong.Id, "۱۰ تا را اشتباه سالم زدم", new DeliveryCounts(70, 10, 0), Later).Value;

        Assert.Equal(wrong.Id, corrected.Reversal.ReversesId);
        Assert.Equal(workOrder.Deliveries[1], corrected.Reversal);
        Assert.Equal(workOrder.Deliveries[2], corrected.Check);
        Assert.Equal(workOrder.PayFor(wrong), workOrder.PayFor(corrected.Reversal));
        Assert.Equal(Money.Rial(8_400_000), workOrder.PayFor(corrected.Check!));
    }

    [Fact]
    public void A_correction_that_only_takes_the_check_back_answers_no_check()
    {
        var workOrder = Issued(100);
        var wrong = Deliver(workOrder, 40);

        var corrected = workOrder.CorrectDelivery(2, wrong.Id, "مال برگه‌ی دیگری بود", DeliveryCounts.None, Later).Value;

        Assert.Null(corrected.Check);
        Assert.Equal(Money.Rial(4_800_000), workOrder.PayFor(corrected.Reversal));
    }

    [Fact]
    public void Pieces_taken_back_are_unpaid()
    {
        var workOrder = Issued(100);

        Assert.True(workOrder.Cancel(1, "تعداد را اشتباه نوشتم", Now).IsSuccess);

        Assert.Equal(Money.Rial(0), workOrder.PayFor(workOrder.Deliveries.Single()));
    }

    [Fact]
    public void A_row_is_paid_only_at_its_own_work_orders_rate()
    {
        var workOrder = Issued(100);
        var other = Issued(100, Money.Rial(500_000));

        Assert.Throws<ArgumentException>(() => workOrder.PayFor(Deliver(other, 10)));
    }
}
