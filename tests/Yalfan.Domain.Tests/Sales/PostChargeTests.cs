using Yalfan.Domain.Common;
using Yalfan.Domain.Sales;

namespace Yalfan.Domain.Tests.Sales;

/// <summary>What the post costs a buyer (task 12.2, ADR 0100).</summary>
public class PostChargeTests
{
    [Theory]
    [InlineData(1, 2_000_000)]
    [InlineData(59_999_999, 2_000_000)]
    [InlineData(60_000_000, 0)]
    [InlineData(90_000_000, 0)]
    public void It_is_one_amount_until_the_purchase_it_is_free_from(long bags, long cost) =>
        Assert.Equal(Money.Rial(cost), Charge().For(Money.Rial(bags)));

    [Fact]
    public void With_no_such_purchase_it_is_never_free() =>
        Assert.Equal(Money.Rial(2_000_000), PostCharge.Set(Money.Rial(2_000_000), null).Value.For(Money.Rial(900_000_000)));

    [Fact]
    public void A_change_raises_the_revision_and_a_stale_page_changes_nothing()
    {
        var charge = Charge();

        Assert.True(charge.Change(1, Money.Rial(2_500_000), null).IsSuccess);
        Assert.Equal((2, Money.Rial(2_500_000), (Money?)null), (charge.Revision, charge.Price, charge.FreeFrom));

        Assert.Equal(SalesErrors.PostChargeChanged, charge.Change(1, Money.Rial(3_000_000), null).Error);
        Assert.Equal((2, Money.Rial(2_500_000)), (charge.Revision, charge.Price));

        // The same again is no change.
        Assert.True(charge.Change(2, Money.Rial(2_500_000), null).IsSuccess);
        Assert.Equal(2, charge.Revision);
    }

    [Fact]
    public void An_amount_that_cannot_be_is_refused_and_changes_neither()
    {
        var charge = Charge();

        Assert.Equal(SalesErrors.PostChargeNotPositive, charge.Change(1, Money.Rial(0), Money.Rial(60_000_000)).Error);
        Assert.Equal(SalesErrors.PostChargeNotPositive, charge.Change(1, Money.Rial(1), Money.Rial(0)).Error);
        Assert.Equal(SalesErrors.PostChargeTooLarge, charge.Change(1, Money.Rial(1), Money.Rial(PostCharge.MaxAmount + 1)).Error);
        Assert.Equal((1, Money.Rial(2_000_000), Money.Rial(60_000_000)), (charge.Revision, charge.Price, charge.FreeFrom));
    }

    private static PostCharge Charge() => PostCharge.Set(Money.Rial(2_000_000), Money.Rial(60_000_000)).Value;
}
