namespace Yalfan.Domain.Inventory;

/// <summary>
/// What there is of one material, worked out from its rows (task 6.2, ADR 0004): the last count, and what was bought
/// since. A row taken back, and the row that took it back, are left out as if neither had been written.
/// <para>
/// So the stock never goes below zero: a count is zero or more, a purchase is more than zero, and nothing takes from
/// it. A later kind of row that does must keep that rule itself.
/// </para>
/// </summary>
public sealed class MaterialStock
{
    /// <summary>The count each standing one follows and what was bought between the two, by the count's id.</summary>
    private readonly Dictionary<Guid, decimal> _used = [];

    private MaterialStock(IReadOnlyCollection<StockMovement> movements)
    {
        Revision = movements.Count == 0 ? 0 : movements.Max(movement => movement.Number);

        var takenBack = movements.Where(movement => movement.IsReversal).Select(movement => movement.ReversesId!.Value).ToHashSet();
        var standing = movements
            .Where(movement => !movement.IsReversal && !takenBack.Contains(movement.Id))
            .OrderBy(movement => movement.Number)
            .ToList();
        EnsureOneUnit(standing);

        var counts = standing.Where(movement => movement.Kind == StockMovementKind.Count).ToList();

        // What was bought before each count and after the one before it; the last place is after every count.
        var bought = new decimal[counts.Count + 1];
        foreach (var purchase in standing.Where(movement => movement.Kind == StockMovementKind.Purchase))
        {
            var place = counts.FindIndex(purchase.IsIn);
            bought[place < 0 ? counts.Count : place] += purchase.Amount;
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

    /// <summary>Whether it is running out: counted, and less than <paramref name="lowLevel"/>, where one is set.</summary>
    public bool IsBelow(decimal? lowLevel) => OnHand is { } onHand && onHand < lowLevel;

    /// <summary>A unit is changed only when no row stands (ADR 0004), so two among them are a bug, never added up.</summary>
    private static void EnsureOneUnit(List<StockMovement> standing)
    {
        if (standing.Select(movement => movement.Unit).Distinct().Count() > 1)
        {
            throw new InvalidOperationException("A material's standing rows are in one unit.");
        }
    }
}
