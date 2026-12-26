using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Domain.Tests.Inventory;

/// <summary>One row of a material's stock (task 6.2, ADR 0004).</summary>
public class StockMovementTests
{
    private static readonly Guid Lining = Guid.CreateVersion7();

    private static readonly DateOnly Today = new(2026, 12, 26);

    private static readonly DateTimeOffset Now = new(2026, 12, 26, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_purchase_keeps_what_came_in_which_unit_and_on_which_day()
    {
        var row = Purchase(50.5m, Today.AddDays(-3)).Value;

        Assert.Equal(StockMovementKind.Purchase, row.Kind);
        Assert.Equal(50.5m, row.Amount);
        Assert.Equal(MaterialUnits.Metre, row.Unit);
        Assert.Equal(Today.AddDays(-3), row.OccurredOn);
        Assert.Equal(Now, row.RecordedAt);
        Assert.Null(row.Reason);
        Assert.False(row.IsReversal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_001)]
    public void A_purchase_is_more_than_zero_and_within_reason(int amount)
    {
        Assert.Equal(InventoryErrors.AmountOutOfRange, Purchase(amount, Today).Error);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1_000_001)]
    public void A_count_is_zero_or_more_and_within_reason(int amount)
    {
        Assert.Equal(InventoryErrors.CountOutOfRange, Count(amount).Error);
    }

    [Fact]
    public void An_empty_shelf_is_counted_as_zero()
    {
        var row = Count(0).Value;

        Assert.Equal(0, row.Amount);
        Assert.Equal(Today, row.OccurredOn);
    }

    [Fact]
    public void An_amount_is_no_finer_than_its_unit_is_divided()
    {
        Assert.Equal(QuantityErrors.TooPrecise, StockMovement.Purchase(Lining, Unit.Piece, 2.5m, Today, 1, Today, Now).Error);
        Assert.Equal(QuantityErrors.TooPrecise, StockMovement.Count(Lining, MaterialUnits.Roll, 2.25m, 1, Today, Now).Error);
        Assert.True(StockMovement.Count(Lining, MaterialUnits.Roll, 2.5m, 1, Today, Now).IsSuccess);
    }

    [Fact]
    public void A_purchase_came_today_or_within_half_a_year()
    {
        Assert.Equal(InventoryErrors.ReceivedOnFuture, Purchase(5, Today.AddDays(1)).Error);
        Assert.Equal(InventoryErrors.ReceivedOnTooOld, Purchase(5, Today.AddDays(-StockMovement.ReceivedMaxDaysBack - 1)).Error);
        Assert.True(Purchase(5, Today.AddDays(-StockMovement.ReceivedMaxDaysBack)).IsSuccess);
    }

    [Fact]
    public void A_row_taken_back_is_repeated_by_the_row_that_does_it_with_why()
    {
        var purchase = StockMovement.Purchase(Lining, MaterialUnits.Metre, 500, Today.AddDays(-3), 1, Today, Now, onShelfAtCount: true).Value;

        var back = purchase.TakeBack("  یک صفر زیادی زدم ", 2, Now.AddHours(1)).Value;

        Assert.Equal(purchase.Id, back.ReversesId);
        Assert.Equal(
            (purchase.MaterialId, purchase.Kind, purchase.Amount, purchase.Unit, purchase.OccurredOn, purchase.OnShelfAtCount),
            (back.MaterialId, back.Kind, back.Amount, back.Unit, back.OccurredOn, back.OnShelfAtCount));
        Assert.Equal("یک صفر زیادی زدم", back.Reason);
        Assert.Equal(2, back.Number);
        Assert.Equal(Now.AddHours(1), back.RecordedAt);
    }

    [Fact]
    public void A_row_that_takes_another_back_is_never_taken_back()
    {
        var back = Count(5).Value.TakeBack("اشتباه", 2, Now).Value;

        Assert.Equal(InventoryErrors.MovementReversed, back.TakeBack("اشتباه", 3, Now).Error);
    }

    [Fact]
    public void Taking_back_says_why_in_a_short_sentence()
    {
        var row = Count(5).Value;

        Assert.Equal(InventoryErrors.ReasonRequired, row.TakeBack(null, 2, Now).Error);
        Assert.Equal(InventoryErrors.ReasonRequired, row.TakeBack("  ", 2, Now).Error);
        Assert.Equal(InventoryErrors.ReasonTooLong, row.TakeBack(new string('ا', StockMovement.ReasonMaxLength + 1), 2, Now).Error);
        Assert.True(row.TakeBack(new string('ا', StockMovement.ReasonMaxLength), 2, Now).IsSuccess);
    }

    [Fact]
    public void A_row_out_of_its_place_is_a_bug()
    {
        var row = StockMovement.Count(Lining, MaterialUnits.Metre, 5, 3, Today, Now).Value;

        Assert.Throws<ArgumentException>(() => StockMovement.Count(Guid.Empty, MaterialUnits.Metre, 5, 1, Today, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => StockMovement.Count(Lining, MaterialUnits.Metre, 5, 0, Today, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => row.TakeBack("اشتباه", 3, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => row.TakeBack("اشتباه", 4, Now.AddMinutes(-1)));
    }

    private static Result<StockMovement> Purchase(decimal amount, DateOnly receivedOn) =>
        StockMovement.Purchase(Lining, MaterialUnits.Metre, amount, receivedOn, 1, Today, Now);

    private static Result<StockMovement> Count(decimal amount) =>
        StockMovement.Count(Lining, MaterialUnits.Metre, amount, 1, Today, Now);
}
