using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Domain.Tests.Inventory;

/// <summary>What there is of a material, worked out from what was bought and counted (task 6.2, ADR 0004).</summary>
public class MaterialStockTests
{
    private static readonly DateOnly Saturday = new(2026, 12, 19);

    [Fact]
    public void A_count_sets_the_stock_a_purchase_adds_to_it_and_what_was_used_is_the_difference()
    {
        // The example the developer approved: 80 metres counted, 50 bought, then 95 counted.
        var rows = new Rows();
        rows.Count(80, Saturday);
        rows.Purchase(50, Saturday.AddDays(2));
        Assert.Equal(130, rows.Stock.OnHand);

        var second = rows.Count(95, Saturday.AddDays(7));

        Assert.Equal(95, rows.Stock.OnHand);
        Assert.Equal(35, rows.Stock.UsedUntil(second));
        Assert.Same(second, rows.Stock.LastCount);
        Assert.Equal(0, rows.Stock.BoughtSince);
        Assert.Equal(3, rows.Stock.Revision);
    }

    [Fact]
    public void Until_it_is_counted_what_there_is_is_not_known()
    {
        var rows = new Rows();
        Assert.Null(rows.Stock.OnHand);
        Assert.Equal(0, rows.Stock.Revision);

        rows.Purchase(50, Saturday);

        Assert.Null(rows.Stock.OnHand);
        Assert.Null(rows.Stock.LastCount);
        Assert.Equal(50, rows.Stock.BoughtSince);
        Assert.False(rows.Stock.IsBelow(100));
    }

    [Fact]
    public void The_first_count_is_the_opening_stock_and_says_nothing_of_what_was_used()
    {
        var rows = new Rows();
        rows.Purchase(50, Saturday);
        var first = rows.Count(60, Saturday.AddDays(1));

        Assert.Equal(60, rows.Stock.OnHand);
        Assert.Null(rows.Stock.UsedUntil(first));
    }

    [Fact]
    public void A_purchase_written_late_that_came_before_the_last_count_does_not_raise_the_stock()
    {
        var rows = new Rows();
        rows.Count(80, Saturday);
        var second = rows.Count(95, Saturday.AddDays(7));
        Assert.Equal(-15, rows.Stock.UsedUntil(second));

        // It came on Monday, was counted on the shelf the next Saturday, and its invoice is found on Sunday.
        rows.Purchase(50, Saturday.AddDays(2));

        Assert.Equal(95, rows.Stock.OnHand);
        Assert.Equal(0, rows.Stock.BoughtSince);
        Assert.Equal(35, rows.Stock.UsedUntil(second));
    }

    [Fact]
    public void A_purchase_of_the_counts_own_day_is_in_it_only_when_it_was_written_first()
    {
        var before = new Rows();
        before.Count(80, Saturday);
        before.Purchase(50, Saturday.AddDays(7));
        before.Count(120, Saturday.AddDays(7));

        var after = new Rows();
        after.Count(80, Saturday);
        after.Count(70, Saturday.AddDays(7));
        after.Purchase(50, Saturday.AddDays(7));

        Assert.Equal(120, before.Stock.OnHand);
        Assert.Equal(120, after.Stock.OnHand);
    }

    [Theory]
    [InlineData(true, 120)]
    [InlineData(false, 170)]
    public void A_purchase_put_right_after_the_count_of_its_day_is_in_it_when_it_was_on_the_shelf(bool onShelf, int expected)
    {
        // 500 typed for 50, the shelf counted the same day at 120, and only then the mistake seen (ADR 0004 point 17).
        var rows = new Rows();
        rows.Count(100, Saturday);
        var wrong = rows.Purchase(500, Saturday.AddDays(7));
        var count = rows.Count(120, Saturday.AddDays(7));
        rows.TakeBack(wrong);
        Assert.Equal(-20, rows.Stock.UsedUntil(count));
        Assert.True(rows.Stock.AsksIfOnShelf(Saturday.AddDays(7)));

        rows.Purchase(50, Saturday.AddDays(7), onShelf: onShelf);

        Assert.Equal(expected, rows.Stock.OnHand);
        Assert.Equal(onShelf ? 0 : 50, rows.Stock.BoughtSince);
        Assert.Equal(onShelf ? 30 : -20, rows.Stock.UsedUntil(count));
    }

    [Fact]
    public void Only_a_purchase_of_the_last_counts_own_day_is_asked_whether_it_was_on_the_shelf()
    {
        var rows = new Rows();
        Assert.False(rows.Stock.AsksIfOnShelf(Saturday));

        rows.Count(80, Saturday);
        rows.Count(95, Saturday.AddDays(7));

        Assert.True(rows.Stock.AsksIfOnShelf(Saturday.AddDays(7)));
        Assert.False(rows.Stock.AsksIfOnShelf(Saturday));
        Assert.False(rows.Stock.AsksIfOnShelf(Saturday.AddDays(6)));
        Assert.False(rows.Stock.AsksIfOnShelf(Saturday.AddDays(8)));
    }

    [Fact]
    public void Of_two_counts_of_one_day_the_answer_is_about_the_later()
    {
        var rows = new Rows();
        rows.Count(80, Saturday);
        var second = rows.Count(120, Saturday);
        rows.Purchase(50, Saturday, onShelf: true);

        Assert.Equal(120, rows.Stock.OnHand);
        Assert.Equal(10, rows.Stock.UsedUntil(second));
    }

    [Fact]
    public void A_purchase_that_was_on_the_shelf_is_in_the_count_made_again_in_the_place_of_the_one_taken_back()
    {
        var rows = new Rows();
        rows.Count(80, Saturday);
        var wrong = rows.Count(1200, Saturday.AddDays(7));
        rows.Purchase(50, Saturday.AddDays(7), onShelf: true);

        // With the wrong count gone the purchase is since the one before it, and the count made again has it.
        rows.TakeBack(wrong);
        Assert.Equal(130, rows.Stock.OnHand);

        var again = rows.Count(120, Saturday.AddDays(7));
        Assert.Equal(120, rows.Stock.OnHand);
        Assert.Equal(10, rows.Stock.UsedUntil(again));
    }

    [Fact]
    public void An_answer_about_a_count_taken_back_is_never_about_an_earlier_count_of_the_same_day()
    {
        var rows = new Rows();
        rows.Count(100, Saturday);
        var second = rows.Count(150, Saturday);
        var purchase = rows.Purchase(50, Saturday, onShelf: true);
        Assert.Equal(150, rows.Stock.OnHand);
        Assert.True(rows.Stock.OnShelfAtCount(purchase));
        Assert.Equal(150, rows.Stock.OnHandWithout(second));

        // Whether it was there at the first count was never asked, so it is bought since then, and the row says neither.
        rows.TakeBack(second);
        Assert.Equal(150, rows.Stock.OnHand);
        Assert.Equal(50, rows.Stock.BoughtSince);
        Assert.Null(rows.Stock.OnShelfAtCount(purchase));

        var again = rows.Count(150, Saturday);
        Assert.Equal(150, rows.Stock.OnHand);
        Assert.Equal(0, rows.Stock.UsedUntil(again));
    }

    [Fact]
    public void An_answer_is_about_the_count_that_stood_when_it_was_given()
    {
        // The later count was taken back before the purchase was written: the answer is about the first, which stands.
        var rows = new Rows();
        rows.Count(100, Saturday);
        rows.TakeBack(rows.Count(1500, Saturday));
        var purchase = rows.Purchase(50, Saturday, onShelf: true);

        Assert.Equal(100, rows.Stock.OnHand);
        Assert.True(rows.Stock.OnShelfAtCount(purchase));
    }

    [Fact]
    public void Taking_back_a_purchase_since_the_last_count_takes_its_amount_off_the_stock()
    {
        var rows = new Rows();
        rows.Count(80, Saturday);
        var purchase = rows.Purchase(500, Saturday.AddDays(1));
        rows.TakeBack(purchase);
        rows.Purchase(50, Saturday.AddDays(1));

        Assert.Equal(130, rows.Stock.OnHand);
        Assert.Equal(4, rows.Stock.Revision);
    }

    [Fact]
    public void Taking_back_a_purchase_the_last_count_has_in_it_changes_only_what_was_used()
    {
        var rows = new Rows();
        rows.Count(80, Saturday);
        var purchase = rows.Purchase(50, Saturday.AddDays(2));
        var second = rows.Count(95, Saturday.AddDays(7));

        rows.TakeBack(purchase);

        Assert.Equal(95, rows.Stock.OnHand);
        Assert.Equal(-15, rows.Stock.UsedUntil(second));
    }

    [Fact]
    public void Taking_back_the_last_count_goes_back_to_the_one_before_it_with_all_that_was_bought_since()
    {
        var rows = new Rows();
        rows.Count(80, Saturday);
        rows.Purchase(50, Saturday.AddDays(2));
        var second = rows.Count(9, Saturday.AddDays(7));
        rows.Purchase(20, Saturday.AddDays(8));
        Assert.Equal(29, rows.Stock.OnHand);

        rows.TakeBack(second);

        Assert.Equal(150, rows.Stock.OnHand);
        Assert.Equal(Saturday, rows.Stock.LastCount!.OccurredOn);
        Assert.Null(rows.Stock.UsedUntil(second));
    }

    [Fact]
    public void Taking_back_the_only_count_leaves_the_stock_not_known_again()
    {
        var rows = new Rows();
        rows.TakeBack(rows.Count(80, Saturday));

        Assert.Null(rows.Stock.OnHand);
        Assert.Equal(2, rows.Stock.Revision);
    }

    [Fact]
    public void Taking_back_a_count_between_two_joins_what_was_used_before_and_after_it()
    {
        var rows = new Rows();
        rows.Count(80, Saturday);
        rows.Purchase(50, Saturday.AddDays(2));
        var middle = rows.Count(95, Saturday.AddDays(7));
        rows.Purchase(10, Saturday.AddDays(8));
        var last = rows.Count(65, Saturday.AddDays(14));
        Assert.Equal(40, rows.Stock.UsedUntil(last));

        rows.TakeBack(middle);

        Assert.Equal(65, rows.Stock.OnHand);
        Assert.Equal(75, rows.Stock.UsedUntil(last));
    }

    [Theory]
    [InlineData(20, 20, false)]
    [InlineData(19.99, 20, true)]
    [InlineData(0, 20, true)]
    [InlineData(5, null, false)]
    public void It_is_running_out_when_there_is_less_than_the_low_level(double counted, int? lowLevel, bool expected)
    {
        var rows = new Rows();
        rows.Count((decimal)counted, Saturday);

        Assert.Equal(expected, rows.Stock.IsBelow(lowLevel));
    }

    [Fact]
    public void The_stock_is_never_below_zero_and_a_row_taken_back_is_as_if_never_written()
    {
        // The roadmap's check for 6.2, over many mixed runs of purchases, late ones too, counts and rows taken back.
        for (var seed = 0; seed < 200; seed++)
        {
            var random = new Random(seed);
            var rows = new Rows();
            var takenBack = new HashSet<Guid>();
            var askedAbout = new Dictionary<Guid, Guid>();
            var today = Saturday;

            for (var step = 0; step < 40; step++)
            {
                today = today.AddDays(random.Next(0, 3));
                var standing = rows.All.Where(row => !row.IsReversal && !takenBack.Contains(row.Id)).ToList();
                switch (random.Next(0, 4))
                {
                    case 0:
                        rows.Count(random.Next(0, 200), today);
                        break;
                    case 1 when standing.Count > 0:
                        var row = standing[random.Next(standing.Count)];
                        rows.TakeBack(row);
                        takenBack.Add(row.Id);
                        break;
                    default:
                        var receivedOn = today.AddDays(-random.Next(0, 10));
                        var before = rows.Stock;
                        var asked = before.AsksIfOnShelf(receivedOn);
                        var purchase = rows.Purchase(
                            random.Next(1, 100), receivedOn, today, onShelf: asked ? random.Next(0, 2) == 0 : null);
                        if (asked)
                        {
                            askedAbout.Add(purchase.Id, before.LastCount!.Id);
                        }

                        break;
                }

                var stock = rows.Stock;
                Assert.True(stock.OnHand is null or >= 0, $"seed {seed}, step {step}: {stock.OnHand}");

                // Worked out apart from the code: the last count that stands, and what stands beside it and was not there.
                standing = rows.All.Where(each => !each.IsReversal && !takenBack.Contains(each.Id)).ToList();
                var last = standing.LastOrDefault(each => each.Kind == StockMovementKind.Count);
                var since = standing
                    .Where(each => each.Kind == StockMovementKind.Purchase)
                    .Where(each => last is null
                        || each.OccurredOn > last.OccurredOn
                        || (each.OccurredOn == last.OccurredOn
                            && each.Number > last.Number
                            && !(each.OnShelfAtCount == true && askedAbout[each.Id] == last.Id)))
                    .Sum(each => each.Amount);
                Assert.Equal(since, stock.BoughtSince);
                Assert.Equal(last?.Amount + since, stock.OnHand);
                Assert.All(
                    standing,
                    each => Assert.Equal(
                        askedAbout.TryGetValue(each.Id, out var count) && !takenBack.Contains(count) ? each.OnShelfAtCount : null,
                        stock.OnShelfAtCount(each)));

                // As if never written, an answer about a count taken back too.
                var clean = MaterialStock.Of(standing
                    .Select(each => askedAbout.TryGetValue(each.Id, out var count) && takenBack.Contains(count) ? Unasked(each) : each)
                    .ToList());
                Assert.Equal(clean.OnHand, stock.OnHand);
                Assert.Equal(clean.BoughtSince, stock.BoughtSince);
                Assert.All(rows.All, each => Assert.Equal(takenBack.Contains(each.Id) ? null : clean.UsedUntil(each), stock.UsedUntil(each)));

                // What the page is told before a row is taken back is what there is once it has been.
                Assert.All(
                    standing,
                    each => Assert.Equal(rows.StockOnceTakenBack(each).OnHand, stock.OnHandWithout(each)));
            }
        }
    }

    [Fact]
    public void Rows_of_another_unit_count_only_as_taken_back()
    {
        var rows = new Rows();
        var wrong = rows.Count(3, Saturday, MaterialUnits.Roll);
        rows.TakeBack(wrong);
        rows.Count(80, Saturday);
        Assert.Equal(80, rows.Stock.OnHand);

        // A unit is changed only when no row stands, so two units standing are a bug and are never added up.
        rows.Purchase(3, Saturday, unit: MaterialUnits.Roll);
        Assert.Throws<InvalidOperationException>(() => rows.Stock);
    }

    [Fact]
    public void A_stock_is_of_one_material()
    {
        var one = new Rows();
        one.Count(80, Saturday);
        var other = new Rows();
        other.Count(80, Saturday);

        Assert.Throws<ArgumentException>(() => MaterialStock.Of([.. one.All, .. other.All]));
    }

    /// <summary>The same purchase, of which nothing was asked.</summary>
    private static StockMovement Unasked(StockMovement purchase) =>
        StockMovement.Purchase(
            purchase.MaterialId, purchase.Unit, purchase.Amount, purchase.OccurredOn, purchase.Number, purchase.OccurredOn, purchase.RecordedAt).Value;

    /// <summary>One material's rows, numbered as they are written, given back in no particular order.</summary>
    private sealed class Rows
    {
        private readonly Guid _material = Guid.CreateVersion7();
        private readonly List<StockMovement> _rows = [];

        public IReadOnlyList<StockMovement> All => _rows;

        public MaterialStock Stock => MaterialStock.Of(_rows.AsEnumerable().Reverse().ToList());

        private int Next => _rows.Count + 1;

        private DateTimeOffset Now => new DateTimeOffset(2026, 12, 19, 8, 0, 0, TimeSpan.Zero).AddMinutes(Next);

        /// <summary>The stock were <paramref name="row"/> taken back, by the row that does it and not written here.</summary>
        public MaterialStock StockOnceTakenBack(StockMovement row) =>
            MaterialStock.Of([.. _rows, row.TakeBack("اشتباه نوشتم", Next, Now).Value]);

        public StockMovement Purchase(
            decimal amount, DateOnly receivedOn, DateOnly? today = null, Unit? unit = null, bool? onShelf = null) =>
            Add(StockMovement.Purchase(
                _material, unit ?? MaterialUnits.Metre, amount, receivedOn, Next, today ?? receivedOn, Now, onShelf));

        public StockMovement Count(decimal amount, DateOnly today, Unit? unit = null) =>
            Add(StockMovement.Count(_material, unit ?? MaterialUnits.Metre, amount, Next, today, Now));

        public StockMovement TakeBack(StockMovement row) => Add(row.TakeBack("اشتباه نوشتم", Next, Now));

        private StockMovement Add(Result<StockMovement> row)
        {
            _rows.Add(row.Value);
            return row.Value;
        }
    }
}
