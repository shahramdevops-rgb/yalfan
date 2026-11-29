using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

public class PieceRateTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly Guid Sewing = Guid.CreateVersion7();
    private static readonly DateOnly Day = new(2026, 11, 23);
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 9, 30, 0, TimeSpan.Zero);

    private static ProductPart Outside(string name = "تنه") =>
        ProductPart.Add([], Model, name, PartPlace.Outside, Sewing).Value;

    [Fact]
    public void A_rate_keeps_what_was_entered()
    {
        var body = Outside();

        var rate = PieceRate.Create(body, Money.Rial(1_200_000), Day, Now).Value;

        Assert.Equal(body.Id, rate.PartId);
        Assert.Equal(Money.Rial(1_200_000), rate.Amount);
        Assert.Equal(Day, rate.StartsOn);
        Assert.Equal(Now, rate.EnteredAt);
    }

    [Fact]
    public void A_part_done_inside_the_workshop_takes_no_rate()
    {
        var ironing = ProductPart.WorkshopParts(Model)[0];

        Assert.Equal(ProductionErrors.PartInside, PieceRate.Create(ironing, Money.Rial(50_000), Day, Now).Error);
    }

    [Fact]
    public void A_switched_off_part_takes_no_new_rate()
    {
        var pocket = Outside("جیب عقب");
        pocket.Deactivate();

        Assert.Equal(ProductionErrors.PartInactive, PieceRate.Create(pocket, Money.Rial(50_000), Day, Now).Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_rate_is_more_than_zero(long amount)
    {
        Assert.Equal(ProductionErrors.RateNotPositive, PieceRate.Create(Outside(), Money.Rial(amount), Day, Now).Error);
    }

    [Fact]
    public void A_rate_is_paid_in_rial()
    {
        Assert.Throws<ArgumentException>(() => PieceRate.Create(Outside(), new Money(500, Currency.Usd), Day, Now));
    }

    [Fact]
    public void A_rate_names_a_part()
    {
        Assert.Throws<ArgumentNullException>(() => PieceRate.Create(null!, Money.Rial(1), Day, Now));
    }
}
