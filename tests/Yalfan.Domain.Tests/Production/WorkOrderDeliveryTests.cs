using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

/// <summary>
/// Pieces brought back and checked the moment they arrive, and a wrong check corrected by a
/// reversal (ADR 0035). What has come back never exceeds what was given out.
/// </summary>
public class WorkOrderDeliveryTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 11, 29);
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 9, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(3);
    private static readonly Money CardRate = Money.Rial(1_000_000);

    /// <summary>A work order of <paramref name="quantity"/> pieces, at revision 1.</summary>
    private static WorkOrder Issued(int quantity = 100)
    {
        var order = ProductionOrder.Open(3, Model, [new(Guid.CreateVersion7(), 250)], null, Today, Now).Value;
        var part = ProductPart.Add([], Model, "تنه", PartPlace.Outside, Guid.CreateVersion7()).Value;
        var rate = PieceRate.Create(part, CardRate, new DateOnly(2026, 1, 1), Now.AddDays(-30)).Value;
        return order.IssueWork(12, part, [], rate, Guid.CreateVersion7(), quantity, new(RateKind.Model, CardRate), Today.AddDays(7), Today, Now).Value;
    }

    private static DeliveryCounts Counts(int accepted, int rework = 0, int rejected = 0) => new(accepted, rework, rejected);

    private static WorkOrderDelivery Deliver(WorkOrder workOrder, DeliveryCounts counts) =>
        workOrder.RecordDelivery(workOrder.Revision, counts, Now).Value;

    [Fact]
    public void A_delivery_is_counted_and_raises_the_revision()
    {
        var workOrder = Issued();

        var check = Deliver(workOrder, Counts(70, 10, 2));

        Assert.Equal(1, check.Number);
        Assert.Equal(workOrder.Id, check.WorkOrderId);
        Assert.Equal(Counts(70, 10, 2), check.Counts);
        Assert.Equal(Now, check.RecordedAt);
        Assert.False(check.IsReversal);
        Assert.Null(check.Reason);
        Assert.Equal(2, workOrder.Revision);

        Assert.Equal(70, workOrder.Accepted);
        Assert.Equal(2, workOrder.Rejected);
        Assert.Equal(28, workOrder.Outstanding);
        Assert.Equal(10, workOrder.ReworkOutstanding);
    }

    [Fact]
    public void Several_deliveries_never_bring_back_more_than_was_given_out()
    {
        var workOrder = Issued();
        Deliver(workOrder, Counts(60));
        Deliver(workOrder, Counts(20, 5, 5));

        // Fifteen left, five of them rework: sixteen is one too many, and nothing changes.
        Assert.Equal(15, workOrder.Outstanding);
        var over = workOrder.RecordDelivery(3, Counts(16), Now);
        Assert.Equal(ProductionErrors.DeliveryOverOutstanding, over.Error);
        Assert.Equal(3, workOrder.Revision);
        Assert.Equal(15, workOrder.Outstanding);

        // The rework counts as still out, so it may come back again, here every last piece.
        Deliver(workOrder, Counts(14, 0, 1));
        Assert.Equal(0, workOrder.Outstanding);
        Assert.Equal(94, workOrder.Accepted);
        Assert.Equal(6, workOrder.Rejected);
        Assert.Equal(0, workOrder.ReworkOutstanding);
        Assert.Equal(ProductionErrors.DeliveryOverOutstanding, workOrder.RecordDelivery(4, Counts(0, 1), Now).Error);
    }

    [Fact]
    public void Pieces_sent_back_for_rework_stay_with_him_until_they_come_back_right()
    {
        var workOrder = Issued(10);
        Deliver(workOrder, Counts(0, 10));
        Assert.Equal(10, workOrder.Outstanding);
        Assert.Equal(10, workOrder.ReworkOutstanding);

        Deliver(workOrder, Counts(6, 4));
        Assert.Equal(6, workOrder.Accepted);
        Assert.Equal(4, workOrder.Outstanding);
        Assert.Equal(4, workOrder.ReworkOutstanding);

        Deliver(workOrder, Counts(3, 0, 1));
        Assert.Equal(9, workOrder.Accepted);
        Assert.Equal(1, workOrder.Rejected);
        Assert.Equal(0, workOrder.Outstanding);
        Assert.Equal(0, workOrder.ReworkOutstanding);
    }

    [Fact]
    public void The_pieces_brought_back_are_counted_against_the_rework_first()
    {
        // Given 100; first 80 back: 70 good, 10 for rework. Then 15 back, all good: the ten
        // fixed ones and five new ones, so no rework is left with him (decided on the plan of 2.3).
        var workOrder = Issued();
        Deliver(workOrder, Counts(70, 10));
        Deliver(workOrder, Counts(15));

        Assert.Equal(15, workOrder.Outstanding);
        Assert.Equal(0, workOrder.ReworkOutstanding);

        // Fewer back than the rework: the rest of it is still out.
        var other = Issued();
        Deliver(other, Counts(70, 10));
        Deliver(other, Counts(4));
        Assert.Equal(26, other.Outstanding);
        Assert.Equal(6, other.ReworkOutstanding);
    }

    [Fact]
    public void A_delivery_counts_at_least_one_piece_from_the_page_it_was_typed_on()
    {
        var workOrder = Issued();

        Assert.Equal(ProductionErrors.DeliveryEmpty, workOrder.RecordDelivery(1, DeliveryCounts.None, Now).Error);
        Assert.Equal(ProductionErrors.WorkOrderChanged, workOrder.RecordDelivery(2, Counts(1), Now).Error);
        Assert.Equal(1, workOrder.Revision);
        Assert.Empty(workOrder.Deliveries);

        Deliver(workOrder, Counts(1));
        var stale = workOrder.RecordDelivery(1, Counts(1), Now);
        Assert.Equal(ProductionErrors.WorkOrderChanged, stale.Error);
        Assert.Single(workOrder.Deliveries);
    }

    [Fact]
    public void A_count_out_of_range_is_a_bug_in_the_caller()
    {
        var workOrder = Issued();

        Assert.Throws<ArgumentOutOfRangeException>(() => workOrder.RecordDelivery(1, Counts(-1, 2), Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => workOrder.RecordDelivery(1, Counts(0, DeliveryCounts.MaxCount + 1), Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => workOrder.CorrectDelivery(1, Guid.CreateVersion7(), "x", Counts(0, 0, -1), Now));
    }

    [Fact]
    public void A_wrong_check_is_reversed_and_the_right_counts_entered_and_both_stay()
    {
        var workOrder = Issued();
        var wrong = Deliver(workOrder, Counts(80, 0, 0));

        // Ten of them should have gone back for rework.
        var corrected = workOrder.CorrectDelivery(2, wrong.Id, "  ۱۰ تا را اشتباه سالم زدم ", Counts(70, 10), Later);

        Assert.True(corrected.IsSuccess);
        Assert.Equal(3, workOrder.Revision);
        var rows = workOrder.Deliveries;
        Assert.Equal([1, 2, 3], rows.Select(row => row.Number));

        Assert.True(workOrder.IsReversed(wrong));
        var reversal = rows[1];
        Assert.True(reversal.IsReversal);
        Assert.Equal(wrong.Id, reversal.ReversesId);
        Assert.Equal(wrong.Counts, reversal.Counts);
        Assert.Equal("۱۰ تا را اشتباه سالم زدم", reversal.Reason);
        Assert.Equal(Later, reversal.RecordedAt);

        var right = rows[2];
        Assert.False(right.IsReversal);
        Assert.Equal(Counts(70, 10), right.Counts);
        Assert.False(workOrder.IsReversed(right));

        Assert.Equal(70, workOrder.Accepted);
        Assert.Equal(30, workOrder.Outstanding);
        Assert.Equal(10, workOrder.ReworkOutstanding);
    }

    [Fact]
    public void A_check_typed_on_the_wrong_work_order_is_only_taken_back()
    {
        var workOrder = Issued();
        var wrong = Deliver(workOrder, Counts(40, 0, 5));

        Assert.True(workOrder.CorrectDelivery(2, wrong.Id, "مال برگه‌ی دیگری بود", DeliveryCounts.None, Later).IsSuccess);

        Assert.Equal(2, workOrder.Deliveries.Count);
        Assert.Equal(0, workOrder.Accepted);
        Assert.Equal(0, workOrder.Rejected);
        Assert.Equal(100, workOrder.Outstanding);
    }

    [Fact]
    public void A_correction_may_count_the_pieces_the_wrong_check_took_but_no_more()
    {
        var workOrder = Issued();
        Deliver(workOrder, Counts(50));
        var wrong = Deliver(workOrder, Counts(40, 0, 10));

        // Nothing is with him now; taking the wrong check back gives its fifty again.
        Assert.Equal(0, workOrder.Outstanding);
        Assert.Equal(
            ProductionErrors.DeliveryOverOutstanding,
            workOrder.CorrectDelivery(3, wrong.Id, "دلیل", Counts(51), Later).Error);
        Assert.Equal(3, workOrder.Revision);
        Assert.False(workOrder.IsReversed(wrong));

        Assert.True(workOrder.CorrectDelivery(3, wrong.Id, "دلیل", Counts(45, 0, 5), Later).IsSuccess);
        Assert.Equal(95, workOrder.Accepted);
        Assert.Equal(0, workOrder.Outstanding);
    }

    [Fact]
    public void Reversing_an_earlier_check_recounts_the_rework_from_the_checks_that_stand()
    {
        var workOrder = Issued();
        var first = Deliver(workOrder, Counts(0, 10));
        Deliver(workOrder, Counts(10));
        Assert.Equal(0, workOrder.ReworkOutstanding);

        Assert.True(workOrder.CorrectDelivery(3, first.Id, "دلیل", DeliveryCounts.None, Later).IsSuccess);

        Assert.Equal(10, workOrder.Accepted);
        Assert.Equal(90, workOrder.Outstanding);
        Assert.Equal(0, workOrder.ReworkOutstanding);
    }

    [Fact]
    public void A_check_is_taken_back_once_and_a_reversal_never()
    {
        var workOrder = Issued();
        var wrong = Deliver(workOrder, Counts(20));
        Assert.True(workOrder.CorrectDelivery(2, wrong.Id, "دلیل", Counts(10), Later).IsSuccess);
        var reversal = workOrder.Deliveries[1];

        Assert.Equal(ProductionErrors.DeliveryReversed, workOrder.CorrectDelivery(3, wrong.Id, "دلیل", Counts(15), Later).Error);
        Assert.Equal(ProductionErrors.DeliveryReversed, workOrder.CorrectDelivery(3, reversal.Id, "دلیل", Counts(20), Later).Error);
        Assert.Equal(3, workOrder.Revision);
        Assert.Equal(3, workOrder.Deliveries.Count);
        Assert.Equal(10, workOrder.Accepted);
    }

    [Fact]
    public void A_correction_names_one_of_its_checks_and_says_why_from_the_page_it_was_typed_on()
    {
        var workOrder = Issued();
        var check = Deliver(workOrder, Counts(20));
        var otherCheck = Deliver(Issued(), Counts(20));

        Assert.Equal(ProductionErrors.WorkOrderChanged, workOrder.CorrectDelivery(1, check.Id, "دلیل", Counts(10), Later).Error);
        Assert.Equal(ProductionErrors.DeliveryNotFound, workOrder.CorrectDelivery(2, otherCheck.Id, "دلیل", Counts(10), Later).Error);
        Assert.Equal(ProductionErrors.ReasonRequired, workOrder.CorrectDelivery(2, check.Id, null, Counts(10), Later).Error);
        Assert.Equal(ProductionErrors.ReasonRequired, workOrder.CorrectDelivery(2, check.Id, "   ", Counts(10), Later).Error);
        var tooLong = new string('ب', WorkOrderDelivery.ReasonMaxLength + 1);
        Assert.Equal(ProductionErrors.ReasonTooLong, workOrder.CorrectDelivery(2, check.Id, tooLong, Counts(10), Later).Error);

        // Spaces around it do not count against the length.
        var longest = $" {new string('ب', WorkOrderDelivery.ReasonMaxLength)} ";
        Assert.True(workOrder.CorrectDelivery(2, check.Id, longest, Counts(10), Later).IsSuccess);
    }
}
