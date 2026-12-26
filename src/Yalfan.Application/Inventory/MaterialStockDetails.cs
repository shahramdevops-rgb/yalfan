using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory;

/// <summary>
/// What there is of one material and every row it comes from, oldest first (task 6.2, ADR 0004), in
/// <paramref name="Unit"/>. <paramref name="OnHand"/> is null until the first count, since what was on the shelf before
/// it was never said; <paramref name="CountedOn"/> is that of the last count, because the stock is only as true as it.
/// <paramref name="Revision"/> is sent back with every row written from the page.
/// </summary>
public sealed record MaterialStockDetails(
    Guid MaterialId,
    string Unit,
    decimal? OnHand,
    DateOnly? CountedOn,
    decimal BoughtSince,
    int Revision,
    IReadOnlyList<StockMovementDetails> Movements)
{
    internal static MaterialStockDetails Of(Guid materialId, string unit, IReadOnlyCollection<StockMovement> movements)
    {
        var stock = MaterialStock.Of(movements);
        var takenBackBy = movements
            .Where(movement => movement.ReversesId is not null)
            .ToDictionary(movement => movement.ReversesId!.Value, movement => movement.Id);

        return new MaterialStockDetails(
            materialId,
            unit,
            stock.OnHand,
            stock.LastCount?.OccurredOn,
            stock.BoughtSince,
            stock.Revision,
            movements
                .OrderBy(movement => movement.Number)
                .Select(movement => new StockMovementDetails(
                    movement.Id,
                    movement.Kind,
                    movement.Amount,
                    movement.Unit.Code,
                    movement.OccurredOn,
                    movement.RecordedAt,
                    stock.OnShelfAtCount(movement),
                    stock.UsedUntil(movement),
                    movement.IsReversal || takenBackBy.ContainsKey(movement.Id) ? null : stock.OnHandWithout(movement),
                    movement.ReversesId,
                    takenBackBy.TryGetValue(movement.Id, out var by) ? by : null,
                    movement.Reason))
                .ToList());
    }
}

/// <summary>
/// One row of a material's stock. <paramref name="Used"/> is on a count that follows another: what went between the
/// two, below zero when more was found than there should have been. A row that takes another back
/// (<paramref name="Reverses"/>) repeats its amount and day, and says why. <paramref name="OnShelfAtCount"/> is what
/// was answered for a purchase of a count's own day, until that count is taken back. <paramref name="OnHandWithout"/> is what there would be were a row
/// not taken back taken back now: null when that leaves no count, and on a row that cannot be.
/// </summary>
public sealed record StockMovementDetails(
    Guid Id,
    StockMovementKind Kind,
    decimal Amount,
    string Unit,
    DateOnly OccurredOn,
    DateTimeOffset RecordedAt,
    bool? OnShelfAtCount,
    decimal? Used,
    decimal? OnHandWithout,
    Guid? Reverses,
    Guid? ReversedBy,
    string? Reason);

/// <summary>
/// A material in a list, with what there is of it (task 6.2): <paramref name="OnHand"/> and
/// <paramref name="CountedOn"/> are null until it is counted.
/// </summary>
public sealed record MaterialInStock(
    Guid Id,
    string Name,
    string Unit,
    decimal? LowLevel,
    bool IsActive,
    decimal? OnHand,
    DateOnly? CountedOn)
{
    internal static MaterialInStock Of(Material material, MaterialStock stock) =>
        new(
            material.Id,
            material.Name,
            material.Unit.Code,
            material.LowLevel,
            material.IsActive,
            stock.OnHand,
            stock.LastCount?.OccurredOn);
}
