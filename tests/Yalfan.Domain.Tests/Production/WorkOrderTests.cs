using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

/// <summary>Issuing a work order from a production order, at the rate copied onto it (ADR 0003).</summary>
public class WorkOrderTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly Guid Sewing = Guid.CreateVersion7();
    private static readonly Guid Ali = Guid.CreateVersion7();
    private static readonly Guid Black = Guid.CreateVersion7();
    private static readonly Guid Navy = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 11, 29);
    private static readonly DateOnly Due = Today.AddDays(7);
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 9, 30, 0, TimeSpan.Zero);
    private static readonly Money CardRate = Money.Rial(1_000_000);

    private static readonly AgreedRate AtModelRate = new(RateKind.Model, CardRate);

    /// <summary>An open order of 150 black and 100 navy bags of the model.</summary>
    private static ProductionOrder OpenOrder() =>
        ProductionOrder.Open(3, Model, [new(Black, 150), new(Navy, 100)], null, Today, Now).Value;

    private static ProductPart Outside(string name = "تنه", Guid? model = null) =>
        ProductPart.Add([], model ?? Model, name, PartPlace.Outside, Sewing).Value;

    private static PieceRate RateOf(ProductPart part, Money? amount = null) =>
        PieceRate.Create(part, amount ?? CardRate, new DateOnly(2026, 1, 1), Now.AddDays(-30)).Value;

    private static Result<WorkOrder> Issue(
        ProductionOrder order,
        ProductPart part,
        int quantity,
        IReadOnlyCollection<WorkOrder>? issued = null,
        AgreedRate? rate = null,
        DateOnly? dueOn = null,
        int number = 12) =>
        order.IssueWork(number, part, issued ?? [], RateOf(part), Ali, quantity, rate ?? AtModelRate, dueOn ?? Due, Today, Now);

    [Fact]
    public void A_work_order_copies_the_models_rate_and_raises_the_orders_revision()
    {
        var order = OpenOrder();
        var body = Outside();

        var workOrder = Issue(order, body, 100).Value;

        Assert.Equal(12, workOrder.Number);
        Assert.Equal(order.Id, workOrder.ProductionOrderId);
        Assert.Equal(body.Id, workOrder.PartId);
        Assert.Equal(Ali, workOrder.ContractorId);
        Assert.Equal(100, workOrder.Quantity);
        Assert.Equal(CardRate, workOrder.Rate);
        Assert.Equal(CardRate, workOrder.ModelRate);
        Assert.False(workOrder.HasOtherRate);
        Assert.Equal(Now, workOrder.IssuedAt);
        Assert.Equal(Due, workOrder.DueOn);
        Assert.Equal(1, workOrder.Revision);

        // The order's row keeps the count of pieces given out, so its revision moves.
        Assert.Equal(2, order.Revision);
    }

    [Fact]
    public void Another_rate_is_for_this_work_order_and_the_models_rate_is_kept_beside_it()
    {
        var order = OpenOrder();

        var workOrder = Issue(order, Outside(), 50, rate: new(RateKind.Other, Money.Rial(1_150_000))).Value;

        Assert.Equal(Money.Rial(1_150_000), workOrder.Rate);
        Assert.Equal(CardRate, workOrder.ModelRate);
        Assert.True(workOrder.HasOtherRate);
    }

    [Fact]
    public void The_models_rate_changed_since_the_page_showed_it_is_refused_and_changes_nothing()
    {
        var order = OpenOrder();

        var refused = Issue(order, Outside(), 50, rate: new(RateKind.Model, Money.Rial(900_000)));

        Assert.Equal(ProductionErrors.RateChanged, refused.Error);
        Assert.Equal(1, order.Revision);
    }

    [Fact]
    public void Another_rate_is_above_zero()
    {
        var order = OpenOrder();

        foreach (var amount in new long[] { 0, -1 })
        {
            var refused = Issue(order, Outside(), 50, rate: new(RateKind.Other, Money.Rial(amount)));
            Assert.Equal(ProductionErrors.RateNotPositive, refused.Error);
        }
    }

    [Fact]
    public void No_more_pieces_of_a_part_are_given_out_than_the_order_has_and_each_part_has_its_own_count()
    {
        var order = OpenOrder();
        var body = Outside();
        var handle = Outside("دسته");

        var first = Issue(order, body, 200).Value;
        Assert.Equal(50, order.PiecesLeft(body, [first]));

        Assert.Equal(ProductionErrors.QuantityOverRemaining, Issue(order, body, 51, [first]).Error);
        var second = Issue(order, body, 50, [first]).Value;
        Assert.Equal(0, order.PiecesLeft(body, [first, second]));
        Assert.Equal(ProductionErrors.QuantityOverRemaining, Issue(order, body, 1, [first, second]).Error);

        // Every part is sewn on every piece: the handle still has the whole order to give out.
        Assert.Equal(250, order.PiecesLeft(handle, []));
        Assert.True(Issue(order, handle, 250).IsSuccess);
    }

    [Fact]
    public void A_work_order_gives_out_at_least_one_piece_by_a_day_not_in_the_past()
    {
        var order = OpenOrder();
        var body = Outside();

        Assert.Equal(ProductionErrors.WorkQuantityInvalid, Issue(order, body, 0).Error);
        Assert.Equal(ProductionErrors.DueDatePast, Issue(order, body, 10, dueOn: Today.AddDays(-1)).Error);
        Assert.Equal(Today, Issue(order, body, 10, dueOn: Today).Value.DueOn);
    }

    [Fact]
    public void A_closed_order_gives_out_no_work()
    {
        var order = OpenOrder();
        Assert.True(order.Close(1, Now).IsSuccess);

        Assert.Equal(ProductionErrors.OrderClosed, Issue(order, Outside(), 10).Error);
        Assert.Equal(2, order.Revision);
    }

    [Fact]
    public void Only_an_active_outside_part_of_the_orders_model_with_a_rate_is_given_out()
    {
        var order = OpenOrder();

        var othersPart = Outside(model: Guid.CreateVersion7());
        Assert.Equal(ProductionErrors.PartNotFound, Issue(order, othersPart, 10).Error);

        var ironing = ProductPart.WorkshopParts(Model)[0];
        var inside = order.IssueWork(12, ironing, [], null, Ali, 10, AtModelRate, Due, Today, Now);
        Assert.Equal(ProductionErrors.PartInside, inside.Error);

        var switchedOff = Outside();
        var rate = RateOf(switchedOff);
        switchedOff.Deactivate();
        var inactive = order.IssueWork(12, switchedOff, [], rate, Ali, 10, AtModelRate, Due, Today, Now);
        Assert.Equal(ProductionErrors.PartInactive, inactive.Error);

        var noRate = order.IssueWork(12, Outside(), [], null, Ali, 10, AtModelRate, Due, Today, Now);
        Assert.Equal(ProductionErrors.PartRateMissing, noRate.Error);

        Assert.Equal(1, order.Revision);
    }

    [Fact]
    public void A_rate_in_another_currency_or_another_parts_rate_is_a_bug_in_the_caller()
    {
        var order = OpenOrder();
        var body = Outside();
        var dollars = new AgreedRate(RateKind.Other, new Money(5, Currency.Usd));

        Assert.Throws<ArgumentException>(() => order.IssueWork(12, body, [], RateOf(body), Ali, 10, dollars, Due, Today, Now));
        Assert.Throws<ArgumentException>(() => order.IssueWork(12, body, [], RateOf(Outside("دسته")), Ali, 10, AtModelRate, Due, Today, Now));

        var handlesWork = Issue(order, Outside("دسته"), 10).Value;
        Assert.Throws<ArgumentException>(() => order.PiecesLeft(body, [handlesWork]));
    }

    [Fact]
    public void A_started_order_keeps_its_bags_but_its_due_date_may_change()
    {
        var order = OpenOrder();

        Assert.Equal(
            ProductionErrors.OrderStarted,
            order.Change(1, [new(Black, 140), new(Navy, 100)], null, Today, started: true).Error);
        Assert.Equal(
            ProductionErrors.OrderStarted,
            order.Change(1, [new(Black, 150)], null, Today, started: true).Error);
        Assert.Equal(1, order.Revision);

        // The same bags, in another order, with a new due date.
        Assert.True(order.Change(1, [new(Navy, 100), new(Black, 150)], Due, Today, started: true).IsSuccess);
        Assert.Equal(Due, order.DueOn);
        Assert.Equal(2, order.Revision);
    }

    [Fact]
    public void The_days_late_count_from_the_due_day_while_pieces_are_out()
    {
        var workOrder = Issue(OpenOrder(), Outside(), 100).Value;

        // Due today is not late yet; due yesterday and still out is one day late (ADR 0043).
        Assert.Equal(0, workOrder.DaysLateOn(Due));
        Assert.Equal(1, workOrder.DaysLateOn(Due.AddDays(1)));
        Assert.Equal(9, workOrder.DaysLateOn(Due.AddDays(9)));

        // Rework still with him keeps it late; once every piece is back, it is not late at all.
        Assert.True(workOrder.RecordDelivery(1, new DeliveryCounts(90, 10, 0), Now).IsSuccess);
        Assert.Equal(9, workOrder.DaysLateOn(Due.AddDays(9)));
        Assert.True(workOrder.RecordDelivery(2, new DeliveryCounts(10, 0, 0), Now).IsSuccess);
        Assert.Equal(0, workOrder.DaysLateOn(Due.AddDays(9)));
    }
}
