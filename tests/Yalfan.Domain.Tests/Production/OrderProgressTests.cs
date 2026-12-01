using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

/// <summary>
/// How far an order has come (task 2.8, ADR 0042): its pieces, the counts typed on it, and each
/// outside part's numbers added up from its work orders with the counts the pay reads. The
/// roadmap's check: "300 ordered, 220 sewn, 180 ready" comes from one answer.
/// </summary>
public class OrderProgressTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly Guid Sewing = Guid.CreateVersion7();
    private static readonly Guid Ali = Guid.CreateVersion7();
    private static readonly Guid Reza = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 12, 2);
    private static readonly DateOnly Due = Today.AddDays(7);
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 30, 0, TimeSpan.Zero);
    private static readonly Money CardRate = Money.Rial(1_000_000);
    private static readonly AgreedRate AtModelRate = new(RateKind.Model, CardRate);

    /// <summary>
    /// An open order of 300 bags of a model that has the three inside parts every model starts
    /// with and the outside parts named, each with a rate.
    /// </summary>
    private static Workshop NewWorkshop(params string[] outsideParts)
    {
        var order = ProductionOrder.Open(4, Model, [new(Guid.CreateVersion7(), 200), new(Guid.CreateVersion7(), 100)], null, Today, Now).Value;
        var parts = ProductPart.WorkshopParts(Model).ToList();
        foreach (var name in outsideParts)
        {
            parts.Add(ProductPart.Add(parts, Model, name, PartPlace.Outside, Sewing).Value);
        }

        return new Workshop(order, parts);
    }

    private static DeliveryCounts Counts(int accepted, int rework = 0, int rejected = 0) => new(accepted, rework, rejected);

    private static void Deliver(WorkOrder workOrder, DeliveryCounts counts) =>
        Assert.True(workOrder.RecordDelivery(workOrder.Revision, counts, Now).IsSuccess);

    [Fact]
    public void A_new_order_has_all_its_pieces_left_and_nothing_sewn()
    {
        var shop = NewWorkshop("تنه");

        var progress = shop.Progress();

        Assert.Equal(300, progress.Ordered);
        Assert.Null(progress.Cut);
        Assert.Null(progress.Ready);
        Assert.Equal(0, progress.Sewn);

        // Only the outside part: the inside ones get no work order, so they have nothing to count.
        var body = Assert.Single(progress.Parts);
        Assert.Same(shop.Part("تنه"), body.Part);
        Assert.Equal(new PartProgress(body.Part, Given: 0, Left: 300, Out: 0, Rework: 0, Late: 0, Accepted: 0, Rejected: 0), body);
    }

    [Fact]
    public void A_part_adds_up_its_work_orders_with_the_counts_the_pay_reads()
    {
        var shop = NewWorkshop("تنه");
        var alis = shop.Issue("تنه", Ali, 100);
        shop.Issue("تنه", Reza, 50);
        Deliver(alis, Counts(60, rework: 10, rejected: 5));

        var body = Assert.Single(shop.Progress().Parts);

        Assert.Equal(150, body.Given);
        Assert.Equal(150, body.Left);
        Assert.Equal(60, body.Accepted);
        Assert.Equal(5, body.Rejected);
        Assert.Equal(35 + 50, body.Out);
        Assert.Equal(10, body.Rework);
        Assert.Equal(body.Given, body.Accepted + body.Rejected + body.Out);
    }

    [Fact]
    public void A_reversed_check_is_not_counted()
    {
        var shop = NewWorkshop("تنه");
        var alis = shop.Issue("تنه", Ali, 100);
        Deliver(alis, Counts(50));
        var wrong = alis.Deliveries.Single();
        Assert.True(alis.CorrectDelivery(alis.Revision, wrong.Id, "۱۰ تا را اشتباه سالم زدم", Counts(40, rework: 10), Now).IsSuccess);

        var body = Assert.Single(shop.Progress().Parts);

        Assert.Equal(40, body.Accepted);
        Assert.Equal(10, body.Rework);
        Assert.Equal(60, body.Out);
    }

    [Fact]
    public void Pieces_moved_to_another_contractor_are_counted_once_on_the_work_order_that_has_them()
    {
        var shop = NewWorkshop("تنه");
        var alis = shop.Issue("تنه", Ali, 100);
        Deliver(alis, Counts(20));
        shop.Move(alis, Reza, 30);

        var body = Assert.Single(shop.Progress().Parts);

        Assert.Equal(100, body.Given);
        Assert.Equal(200, body.Left);
        Assert.Equal(20, body.Accepted);
        Assert.Equal(50 + 30, body.Out);
    }

    [Fact]
    public void A_cancelled_work_order_holds_nothing_and_keeps_no_switched_off_part_on_the_list()
    {
        var shop = NewWorkshop("تنه", "دسته");
        var mistaken = shop.Issue("دسته", Ali, 100);
        Assert.True(mistaken.Cancel(mistaken.Revision, "قسمت اشتباه بود", Now).IsSuccess);

        var handle = shop.Progress().Parts.Single(each => each.Part.Name == "دسته");
        Assert.Equal(0, handle.Given);
        Assert.Equal(300, handle.Left);
        Assert.Equal(0, handle.Out);

        shop.Part("دسته").Deactivate();
        Assert.Equal(["تنه"], shop.Progress().Parts.Select(each => each.Part.Name));
    }

    [Fact]
    public void Sewn_is_the_fewest_good_pieces_over_the_outside_parts_switched_on()
    {
        var shop = NewWorkshop("تنه", "دسته", "جیب پشت");
        Deliver(shop.Issue("تنه", Ali, 220), Counts(220));
        Deliver(shop.Issue("دسته", Reza, 300), Counts(250));
        var pocket = shop.Issue("جیب پشت", Ali, 300);
        Deliver(pocket, Counts(240));

        Assert.Equal(220, shop.Progress().Sewn);

        // A part switched off since keeps its numbers on the list but no longer holds the bags back:
        // it is not given out any more.
        shop.Part("تنه").Deactivate();
        var progress = shop.Progress();
        Assert.Equal(240, progress.Sewn);
        Assert.Equal(["تنه", "دسته", "جیب پشت"], progress.Parts.Select(each => each.Part.Name));
        Assert.Equal(220, progress.Parts[0].Accepted);
    }

    [Fact]
    public void A_model_with_no_outside_part_switched_on_has_nothing_sewn_outside()
    {
        Assert.Null(NewWorkshop().Progress().Sewn);
        Assert.Empty(NewWorkshop().Progress().Parts);

        var shop = NewWorkshop("تنه");
        shop.Part("تنه").Deactivate();
        Assert.Null(shop.Progress().Sewn);
        Assert.Empty(shop.Progress().Parts);
    }

    [Fact]
    public void Late_pieces_are_those_still_out_on_work_orders_past_their_due_day()
    {
        var shop = NewWorkshop("تنه");
        var early = shop.Issue("تنه", Ali, 100, dueOn: Today.AddDays(2));
        shop.Issue("تنه", Reza, 50, dueOn: Today.AddDays(10));
        Deliver(early, Counts(30, rework: 5));

        Assert.Equal(0, shop.Progress(today: Today.AddDays(2)).Parts[0].Late);
        Assert.Equal(70, shop.Progress(today: Today.AddDays(3)).Parts[0].Late);
        Assert.Equal(120, shop.Progress(today: Today.AddDays(11)).Parts[0].Late);
    }

    [Fact]
    public void The_counts_typed_on_the_order_are_read_as_typed()
    {
        var shop = NewWorkshop("تنه");
        Assert.True(shop.Order.RecordCounts(shop.Order.Revision, 300, 180).IsSuccess);

        var progress = shop.Progress();

        Assert.Equal(300, progress.Cut);
        Assert.Equal(180, progress.Ready);
    }

    [Fact]
    public void Parts_and_work_orders_of_another_model_or_order_are_a_bug()
    {
        var shop = NewWorkshop("تنه");
        var other = NewWorkshop("تنه");
        var elsewhere = other.Issue("تنه", Ali, 10);
        var foreignPart = ProductPart.Add([], Guid.CreateVersion7(), "تنه", PartPlace.Outside, Sewing).Value;

        Assert.Throws<ArgumentException>(() => OrderProgress.Of(shop.Order, [foreignPart], [], Today));
        Assert.Throws<ArgumentException>(() => OrderProgress.Of(shop.Order, shop.Parts, [elsewhere], Today));
    }

    private sealed class Workshop(ProductionOrder order, List<ProductPart> parts)
    {
        private readonly List<WorkOrder> _workOrders = [];
        private int _number = 1;

        public ProductionOrder Order => order;

        public List<ProductPart> Parts => parts;

        public ProductPart Part(string name) => parts.Single(part => part.Name == name);

        public OrderProgress Progress(DateOnly? today = null) => OrderProgress.Of(order, parts, _workOrders, today ?? Today);

        public WorkOrder Issue(string partName, Guid contractor, int quantity, DateOnly? dueOn = null)
        {
            var part = Part(partName);
            var workOrder = order.IssueWork(
                _number++, part, Issued(part), Rate(part), contractor, quantity, AtModelRate, dueOn ?? Due, Today, Now).Value;
            _workOrders.Add(workOrder);
            return workOrder;
        }

        public void Move(WorkOrder from, Guid contractor, int quantity)
        {
            var part = parts.Single(p => p.Id == from.PartId);
            var moved = order.MoveWork(
                _number++, from, from.Revision, part, Issued(part), Rate(part), contractor, quantity, AtModelRate, Due, Today, Now).Value;
            _workOrders.Add(moved);
        }

        private List<WorkOrder> Issued(ProductPart part) => _workOrders.Where(w => w.PartId == part.Id).ToList();

        private static PieceRate Rate(ProductPart part) =>
            PieceRate.Create(part, CardRate, new DateOnly(2026, 1, 1), Now.AddDays(-30)).Value;
    }
}
