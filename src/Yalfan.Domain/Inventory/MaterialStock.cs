namespace Yalfan.Domain.Inventory;

/// <summary>
/// What there is of one material, worked out from its rows (task 6.2, ADR 0004): the last count, and what was bought
/// since. A row taken back, and the row that took it back, are left out as if neither had been written; a purchase
/// answered of a count taken back is then where its day and its number put it.
/// <para>
/// So the stock never goes below zero: a count is zero or more, a purchase is more than zero, and nothing takes from
/// it. A later kind of row that does must keep that rule itself.
/// </para>
/// </summary>
public sealed class MaterialStock
{
    /// <summary>The count each standing one follows and what was bought between the two, by the count's id.</summary>
    private readonly Dictionary<Guid, decimal> _used = [];

    private readonly IReadOnlyCollection<StockMovement> _movements;

    /// <summary>The number of the row that took each row back, by the id of the one taken back.</summary>
    private readonly Dictionary<Guid, int> _takenBackAt;

    /// <summary>The purchases since the last count: those that are in the stock beside it.</summary>
    private readonly HashSet<Guid> _since = [];

    /// <param name="movements">Every row of the material.</param>
    /// <param name="without">A row reckoned as if it were taken back now, or none.</param>
    private MaterialStock(IReadOnlyCollection<StockMovement> movements, StockMovement? without = null)
    {
        _movements = movements;
        Revision = movements.Count == 0 ? 0 : movements.Max(movement => movement.Number);

        _takenBackAt = movements
            .Where(movement => movement.IsReversal)
            .ToDictionary(movement => movement.ReversesId!.Value, movement => movement.Number);
        if (without is not null)
        {
            _takenBackAt.Add(without.Id, Revision + 1);
        }

        var standing = movements
            .Where(movement => !movement.IsReversal && !_takenBackAt.ContainsKey(movement.Id))
            .OrderBy(movement => movement.Number)
            .ToList();
        EnsureOneUnit(standing);

        var counts = standing.Where(movement => movement.Kind == StockMovementKind.Count).ToList();

        // What was bought before each count and after the one before it; the last place is after every count.
        var bought = new decimal[counts.Count + 1];
        foreach (var purchase in standing.Where(movement => movement.Kind == StockMovementKind.Purchase))
        {
            var place = PlaceOf(purchase, counts);
            bought[place] += purchase.Amount;
            if (place == counts.Count)
            {
                _since.Add(purchase.Id);
            }
        }

        for (var i = 1; i < counts.Count; i++)
        {
            _used[counts[i].Id] = counts[i - 1].Amount + bought[i] - counts[i].Amount;
        }

        LastCount = counts.LastOrDefault();
        BoughtSince = bought[^1];
    }

    /// <summary>The number of the last row, 0 before the first: what a page sends back to show it saw every row (Q.13).</summary>
    public int Revision { get; }

    /// <summary>The last count not taken back; null until one is made.</summary>
    public StockMovement? LastCount { get; }

    /// <summary>What was bought since the last count, or in all while there is none.</summary>
    public decimal BoughtSince { get; }

    /// <summary>
    /// What there is now; null until a count is made, because what was on the shelf before the first purchase was never
    /// said, and a number that leaves it out would be believed.
    /// </summary>
    public decimal? OnHand => LastCount is null ? null : LastCount.Amount + BoughtSince;

    /// <summary><paramref name="movements"/> are one material's, every one, in any order.</summary>
    public static MaterialStock Of(IReadOnlyCollection<StockMovement> movements)
    {
        ArgumentNullException.ThrowIfNull(movements);

        if (movements.Select(movement => movement.MaterialId).Distinct().Count() > 1)
        {
            throw new ArgumentException("A stock is worked out from one material's rows.", nameof(movements));
        }

        return new MaterialStock(movements);
    }

    /// <summary>
    /// What was used between the count before <paramref name="count"/> and it; null for the first count, for a row
    /// taken back and for a purchase. Below zero when more was counted than there should have been, which says a
    /// purchase was not written or one of the counts was wrong.
    /// </summary>
    public decimal? UsedUntil(StockMovement count)
    {
        ArgumentNullException.ThrowIfNull(count);

        return _used.TryGetValue(count.Id, out var used) ? used : null;
    }

    /// <summary>
    /// Whether a purchase that came on <paramref name="receivedOn"/> must say if it was on the shelf at the last count:
    /// it was made on that very day, so neither the day nor the order the two were written in tells. Without the answer
    /// a purchase typed wrong before a count and put right after it would be counted twice (ADR 0004 point 17).
    /// </summary>
    public bool AsksIfOnShelf(DateOnly receivedOn) => LastCount?.OccurredOn == receivedOn;

    /// <summary>
    /// What there would be were <paramref name="movement"/>, a row not taken back, taken back now; null when that would
    /// leave no count. Told before it is done, so the page works out nothing of its own.
    /// </summary>
    public decimal? OnHandWithout(StockMovement movement)
    {
        ArgumentNullException.ThrowIfNull(movement);

        // Any other count stands before the last one, which has all that was bought until it in its number.
        if (movement.Id == LastCount?.Id)
        {
            return new MaterialStock(_movements, movement).OnHand;
        }

        return _since.Contains(movement.Id) ? OnHand - movement.Amount : OnHand;
    }

    /// <summary>
    /// What was answered of <paramref name="purchase"/> while it says where the purchase is; null when it was not asked,
    /// once the count it was about is taken back, and for a row that takes another back.
    /// </summary>
    public bool? OnShelfAtCount(StockMovement purchase)
    {
        ArgumentNullException.ThrowIfNull(purchase);

        return !purchase.IsReversal && AskedAbout(purchase) is not null ? purchase.OnShelfAtCount : null;
    }

    /// <summary>Whether it is running out: counted, and less than <paramref name="lowLevel"/>, where one is set.</summary>
    public bool IsBelow(decimal? lowLevel) => OnHand is { } onHand && onHand < lowLevel;

    /// <summary>
    /// The first of <paramref name="counts"/> that has <paramref name="purchase"/> in its number, or the place after
    /// them all. One answered as on the shelf is in the count it was asked about; when that count is taken back, it is
    /// where its day and its number put it.
    /// </summary>
    private int PlaceOf(StockMovement purchase, List<StockMovement> counts)
    {
        var place = purchase.OnShelfAtCount == true && AskedAbout(purchase) is { } asked
            ? counts.IndexOf(asked)
            : counts.FindIndex(purchase.IsIn);

        return place < 0 ? counts.Count : place;
    }

    /// <summary>
    /// The count an answered purchase was asked about: of those of its day, the last that stood when it was written.
    /// Null once that count is taken back, because an earlier one of the same day was never asked about.
    /// </summary>
    private StockMovement? AskedAbout(StockMovement purchase)
    {
        if (purchase.OnShelfAtCount is null)
        {
            return null;
        }

        var asked = _movements
            .Where(movement => movement is { Kind: StockMovementKind.Count, IsReversal: false }
                && purchase.FollowsOnTheDayOf(movement)
                && !(_takenBackAt.TryGetValue(movement.Id, out var at) && at < purchase.Number))
            .MaxBy(movement => movement.Number);

        return asked is null || _takenBackAt.ContainsKey(asked.Id) ? null : asked;
    }

    /// <summary>A unit is changed only when no row stands (ADR 0004), so two among them are a bug, never added up.</summary>
    private static void EnsureOneUnit(List<StockMovement> standing)
    {
        if (standing.Select(movement => movement.Unit).Distinct().Count() > 1)
        {
            throw new InvalidOperationException("A material's standing rows are in one unit.");
        }
    }
}
