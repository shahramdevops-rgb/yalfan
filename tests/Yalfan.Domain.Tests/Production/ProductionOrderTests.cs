using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

public class ProductionOrderTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly Guid Black = Guid.CreateVersion7();
    private static readonly Guid Navy = Guid.CreateVersion7();
    private static readonly Guid Grey = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 11, 29);
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 9, 30, 0, TimeSpan.Zero);

    private static ProductionOrder OpenOrder(DateOnly? dueOn = null) =>
        ProductionOrder.Open(7, Model, [new(Black, 150), new(Navy, 100)], dueOn, Today, Now).Value;

    private static Dictionary<Guid, int> Counts(ProductionOrder order) =>
        order.Lines.ToDictionary(line => line.VariantId, line => line.Quantity);

    [Fact]
    public void A_new_order_is_open_at_its_first_revision_with_its_bags()
    {
        var order = OpenOrder(Today.AddDays(12));

        Assert.Equal(7, order.Number);
        Assert.Equal(Model, order.ProductId);
        Assert.Equal(ProductionOrderStatus.Open, order.Status);
        Assert.True(order.IsOpen);
        Assert.Equal(1, order.Revision);
        Assert.Equal(Today.AddDays(12), order.DueOn);
        Assert.Equal(Now, order.OpenedAt);
        Assert.Null(order.ClosedAt);
        Assert.Equal(new Dictionary<Guid, int> { [Black] = 150, [Navy] = 100 }, Counts(order));
        Assert.Equal(250, order.TotalQuantity);
    }

    [Fact]
    public void The_due_date_is_optional_but_never_in_the_past()
    {
        Assert.Null(OpenOrder().DueOn);
        Assert.Equal(Today, OpenOrder(Today).DueOn);

        var past = ProductionOrder.Open(7, Model, [new(Black, 1)], Today.AddDays(-1), Today, Now);
        Assert.Equal(ProductionErrors.DueDatePast, past.Error);
    }

    [Fact]
    public void An_order_asks_for_at_least_one_bag_each_once_with_pieces_in_range()
    {
        Assert.Equal(ProductionErrors.OrderBagsRequired, ProductionOrder.Open(7, Model, [], null, Today, Now).Error);
        Assert.Equal(
            ProductionErrors.OrderBagDuplicate,
            ProductionOrder.Open(7, Model, [new(Black, 1), new(Black, 2)], null, Today, Now).Error);

        foreach (var quantity in new[] { 0, -1, ProductionOrder.MaxQuantity + 1 })
        {
            var refused = ProductionOrder.Open(7, Model, [new(Black, quantity)], null, Today, Now);
            Assert.Equal(ProductionErrors.OrderQuantityInvalid, refused.Error);
        }

        Assert.True(ProductionOrder.Open(7, Model, [new(Black, ProductionOrder.MaxQuantity)], null, Today, Now).IsSuccess);
    }

    [Fact]
    public void A_change_keeps_the_lines_of_the_bags_kept_and_raises_the_revision()
    {
        var order = OpenOrder();
        var blackLine = order.Lines.Single(line => line.VariantId == Black).Id;

        var changed = order.Change(1, [new(Black, 120), new(Grey, 30)], Today.AddDays(5), Today, started: false);

        Assert.True(changed.IsSuccess);
        Assert.Equal(new Dictionary<Guid, int> { [Black] = 120, [Grey] = 30 }, Counts(order));
        Assert.Equal(blackLine, order.Lines.Single(line => line.VariantId == Black).Id);
        Assert.Equal(Today.AddDays(5), order.DueOn);
        Assert.Equal(2, order.Revision);
    }

    [Fact]
    public void A_change_of_the_lines_alone_or_the_due_date_alone_raises_the_revision()
    {
        var order = OpenOrder();

        Assert.True(order.Change(1, [new(Black, 150), new(Navy, 99)], null, Today, started: false).IsSuccess);
        Assert.Equal(2, order.Revision);

        Assert.True(order.Change(2, [new(Black, 150), new(Navy, 99)], Today.AddDays(3), Today, started: false).IsSuccess);
        Assert.Equal(3, order.Revision);

        Assert.True(order.Change(3, [new(Black, 150), new(Navy, 99)], null, Today, started: false).IsSuccess);
        Assert.Null(order.DueOn);
        Assert.Equal(4, order.Revision);
    }

    [Fact]
    public void A_save_that_changes_nothing_leaves_the_revision_so_no_other_page_goes_stale()
    {
        var order = OpenOrder(Today.AddDays(4));

        Assert.True(order.Change(1, [new(Navy, 100), new(Black, 150)], Today.AddDays(4), Today, started: false).IsSuccess);

        Assert.Equal(1, order.Revision);
    }

    [Fact]
    public void A_change_from_a_stale_page_is_refused_and_changes_nothing()
    {
        var order = OpenOrder();
        Assert.True(order.Change(1, [new(Black, 10)], null, Today, started: false).IsSuccess);

        var stale = order.Change(1, [new(Navy, 5)], Today.AddDays(9), Today, started: false);

        Assert.Equal(ProductionErrors.OrderChanged, stale.Error);
        Assert.Equal(new Dictionary<Guid, int> { [Black] = 10 }, Counts(order));
        Assert.Null(order.DueOn);
        Assert.Equal(2, order.Revision);
    }

    [Fact]
    public void A_due_date_kept_may_have_passed_but_a_new_one_may_not()
    {
        var order = OpenOrder(Today);
        var tomorrow = Today.AddDays(1);

        // The day after: the order is late, and its numbers can still be corrected.
        Assert.True(order.Change(1, [new(Black, 140), new(Navy, 100)], Today, tomorrow, started: false).IsSuccess);

        Assert.Equal(ProductionErrors.DueDatePast, order.Change(2, [new(Black, 140)], Today.AddDays(-3), tomorrow, started: false).Error);
        Assert.Equal(Today, order.DueOn);
    }

    [Fact]
    public void A_change_checks_its_bags_like_a_new_order()
    {
        var order = OpenOrder();

        Assert.Equal(ProductionErrors.OrderBagsRequired, order.Change(1, [], null, Today, started: false).Error);
        Assert.Equal(ProductionErrors.OrderQuantityInvalid, order.Change(1, [new(Black, 0)], null, Today, started: false).Error);
        Assert.Equal(ProductionErrors.OrderBagDuplicate, order.Change(1, [new(Navy, 1), new(Navy, 1)], null, Today, started: false).Error);
        Assert.Equal(1, order.Revision);
        Assert.Equal(250, order.TotalQuantity);
    }

    [Fact]
    public void A_closed_order_is_not_changed_until_it_is_reopened()
    {
        var order = OpenOrder();
        var later = Now.AddHours(3);

        Assert.True(order.Close(1, later).IsSuccess);
        Assert.Equal(ProductionOrderStatus.Closed, order.Status);
        Assert.Equal(later, order.ClosedAt);
        Assert.Equal(2, order.Revision);

        Assert.Equal(ProductionErrors.OrderClosed, order.Change(2, [new(Black, 1)], null, Today, started: false).Error);

        Assert.True(order.Reopen(2).IsSuccess);
        Assert.True(order.IsOpen);
        Assert.Null(order.ClosedAt);
        Assert.Equal(3, order.Revision);
        Assert.True(order.Change(3, [new(Black, 1)], null, Today, started: false).IsSuccess);
    }

    [Fact]
    public void Closing_or_reopening_from_a_stale_page_is_refused()
    {
        var order = OpenOrder();
        Assert.True(order.Change(1, [new(Black, 1)], null, Today, started: false).IsSuccess);

        Assert.Equal(ProductionErrors.OrderChanged, order.Close(1, Now).Error);
        Assert.True(order.IsOpen);

        Assert.True(order.Close(2, Now).IsSuccess);
        Assert.Equal(ProductionErrors.OrderChanged, order.Reopen(2).Error);
        Assert.False(order.IsOpen);
    }

    [Fact]
    public void Closing_a_closed_order_or_reopening_an_open_one_changes_nothing()
    {
        var order = OpenOrder();

        Assert.True(order.Reopen(1).IsSuccess);
        Assert.Equal(1, order.Revision);

        Assert.True(order.Close(1, Now).IsSuccess);
        Assert.True(order.Close(2, Now.AddDays(1)).IsSuccess);
        Assert.Equal(Now, order.ClosedAt);
        Assert.Equal(2, order.Revision);
    }

    [Fact]
    public void The_counts_typed_from_the_floor_start_untyped_and_are_typed_again_as_work_goes_on()
    {
        var order = OpenOrder();
        Assert.Null(order.CutCount);
        Assert.Null(order.ReadyCount);

        Assert.True(order.RecordCounts(1, 250, null).IsSuccess);
        Assert.Equal(250, order.CutCount);
        Assert.Null(order.ReadyCount);
        Assert.Equal(2, order.Revision);

        // Not capped by the ordered pieces nor by each other: the floor's number is typed as seen.
        Assert.True(order.RecordCounts(2, 260, 0).IsSuccess);
        Assert.Equal(260, order.CutCount);
        Assert.Equal(0, order.ReadyCount);
        Assert.Equal(3, order.Revision);

        // Emptied: back to not typed.
        Assert.True(order.RecordCounts(3, null, null).IsSuccess);
        Assert.Null(order.CutCount);
        Assert.Null(order.ReadyCount);
        Assert.Equal(4, order.Revision);

        // The bags and the due date are not touched.
        Assert.Equal(new Dictionary<Guid, int> { [Black] = 150, [Navy] = 100 }, Counts(order));
    }

    [Fact]
    public void Counts_saved_unchanged_leave_the_revision_so_no_other_page_goes_stale()
    {
        var order = OpenOrder();
        Assert.True(order.RecordCounts(1, 250, 100).IsSuccess);

        Assert.True(order.RecordCounts(2, 250, 100).IsSuccess);
        Assert.Equal(2, order.Revision);
    }

    [Fact]
    public void Counts_from_a_stale_page_or_on_a_closed_order_are_refused_and_change_nothing()
    {
        var order = OpenOrder();
        Assert.True(order.RecordCounts(1, 250, null).IsSuccess);

        Assert.Equal(ProductionErrors.OrderChanged, order.RecordCounts(1, 100, 50).Error);
        Assert.Equal(250, order.CutCount);
        Assert.Null(order.ReadyCount);

        Assert.True(order.Close(2, Now).IsSuccess);
        Assert.Equal(ProductionErrors.OrderClosed, order.RecordCounts(3, 250, 250).Error);
        Assert.Null(order.ReadyCount);
        Assert.Equal(3, order.Revision);

        Assert.True(order.Reopen(3).IsSuccess);
        Assert.True(order.RecordCounts(4, 250, 250).IsSuccess);
    }

    [Fact]
    public void A_count_out_of_range_is_a_bug_the_validator_stops_first()
    {
        var order = OpenOrder();

        Assert.Throws<ArgumentOutOfRangeException>(() => order.RecordCounts(1, -1, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => order.RecordCounts(1, null, ProductionOrder.MaxCount + 1));
        Assert.True(order.RecordCounts(1, ProductionOrder.MaxCount, 0).IsSuccess);
    }
}
