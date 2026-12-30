using Yalfan.Domain.Common;
using Yalfan.Domain.Sales;

namespace Yalfan.Domain.Tests.Sales;

/// <summary>An order left at the store: copies of what was sold, and its total added up (task 12.2, ADR 0100).</summary>
public class SalesOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void It_starts_new_with_the_bags_in_their_order_and_adds_up_with_the_post()
    {
        var order = Place([Bag(10_000_000, 2), Bag(15_000_000, 1)]);

        Assert.Equal((1001, SalesOrderStatus.New, SalesChannel.StoreRetail, Now), (order.Number, order.Status, order.Channel, order.PlacedAt));
        Assert.Equal([1, 2], order.Lines.Select(line => line.Position));
        Assert.Equal([Money.Rial(20_000_000), Money.Rial(15_000_000)], order.Lines.Select(line => line.Amount));
        Assert.Equal(Money.Rial(35_000_000), order.BagsTotal);
        Assert.Equal(Money.Rial(2_000_000), order.PostCost);
        Assert.Equal(Money.Rial(37_000_000), order.Total);
    }

    [Fact]
    public void From_the_purchase_the_post_is_free_from_it_costs_nothing_and_by_another_way_it_is_not_the_workshops()
    {
        var free = Place([Bag(30_000_000, 2)]);
        Assert.Equal((Money.Rial(0), Money.Rial(60_000_000)), (free.PostCost, free.Total));

        foreach (var method in new[] { DeliveryMethod.Tipax, DeliveryMethod.Vatan })
        {
            var onReceipt = Place([Bag(10_000_000, 1)], method);
            Assert.Null(onReceipt.PostCost);
            Assert.Equal(Money.Rial(10_000_000), onReceipt.Total);
        }
    }

    [Fact]
    public void What_the_post_costs_later_changes_no_order_there_is()
    {
        var post = Post();
        var order = Place([Bag(10_000_000, 1)], post: post);

        post.Change(1, Money.Rial(9_000_000), null);

        Assert.Equal(Money.Rial(12_000_000), order.Total);
    }

    [Fact]
    public void It_was_left_for_another_when_any_part_of_whom_where_or_how_differs()
    {
        var order = Place([Bag(10_000_000, 1)]);

        Assert.True(order.WasLeftFor(To()));
        Assert.True(order.WasLeftFor(To(name: " علي ", house: "12 ")));
        Assert.All(
            [
                To(name: "سارا"),
                To(receiver: ("مریم", "09181234567")),
                To(city: "تهران"),
                To(address: "خیابان ارم"),
                To(house: "14"),
                To(unit: "3"),
                To(postalCode: "6517854321"),
                To(method: DeliveryMethod.Tipax),
                To(gift: (true, null)),
            ],
            other => Assert.False(order.WasLeftFor(other), other.ToString()));

        static OrderDelivery To(
            string name = "علی",
            (string?, string?)? receiver = null,
            string city = "همدان",
            string address = "بلوار ارم",
            string house = "12",
            string? unit = null,
            string? postalCode = null,
            DeliveryMethod method = DeliveryMethod.Post,
            (bool, string?) gift = default) =>
            OrderDelivery.Create(name, receiver, city, address, house, unit, postalCode, method, gift).Value;
    }

    [Fact]
    public void An_order_nobody_could_read_is_a_bug_and_is_thrown()
    {
        var twice = Bag(10_000_000, 1);

        Assert.ThrowsAny<ArgumentException>(() => Place([]));
        Assert.ThrowsAny<ArgumentException>(() => Place([Bag(0, 1)]));
        Assert.ThrowsAny<ArgumentException>(() => Place([Bag(10_000_000, 0)]));
        Assert.ThrowsAny<ArgumentException>(() => Place([Bag(10_000_000, SalesOrder.MaxOfOne + 1)]));
        Assert.ThrowsAny<ArgumentException>(() => Place([twice, twice]));
        Assert.ThrowsAny<ArgumentException>(() => Place([.. Enumerable.Range(0, SalesOrder.MaxLines + 1).Select(_ => Bag(1, 1))]));
    }

    private static SalesOrder Place(IReadOnlyList<SoldBag> bags, DeliveryMethod method = DeliveryMethod.Post, PostCharge? post = null) =>
        SalesOrder.Place(
            SalesOrder.FirstNumber,
            Guid.NewGuid(),
            Guid.NewGuid(),
            bags,
            OrderDelivery.Create("علی", null, "همدان", "بلوار ارم", "12", null, null, method, default).Value,
            post ?? Post(),
            Now);

    private static PostCharge Post() => PostCharge.Set(Money.Rial(2_000_000), Money.Rial(60_000_000)).Value;

    private static SoldBag Bag(long price, int count) => new(Guid.NewGuid(), null, 101, 1, "کوله", null, Money.Rial(price), count);
}
