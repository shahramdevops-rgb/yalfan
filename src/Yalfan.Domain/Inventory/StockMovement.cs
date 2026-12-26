using Yalfan.Domain.Common;

namespace Yalfan.Domain.Inventory;

/// <summary>
/// One row of a material's stock (task 6.2, ADR 0004): so much was bought, or so much was counted on the shelf. The
/// stock is worked out from these rows by <see cref="MaterialStock"/> and is stored nowhere, so nothing can disagree
/// with them.
/// <para>
/// A row is never changed or deleted (the database refuses both). A mistake is taken back by a row of its own that
/// names it, with why, and both stay to be read. A row is taken back once, and one that takes another back never is;
/// the row is made again instead.
/// </para>
/// <para>
/// A row that takes another back repeats what it takes back, its kind, amount, unit and day, and not the amount
/// negated as in the money's ledger (ADR 0037): the stock is no plain sum, since a count starts it again, so a
/// negated amount would add up to nothing anyone may use.
/// </para>
/// </summary>
public sealed class StockMovement : Entity
{
    /// <summary>More than the workshop buys or holds of anything, as <see cref="Material.MaxLowLevel"/>: it stops a slip of the finger.</summary>
    public const decimal MaxAmount = Material.MaxLowLevel;

    /// <summary>A reason is a short sentence («عدد را اشتباه نوشتم»), as in the money's ledger.</summary>
    public const int ReasonMaxLength = 200;

    /// <summary>
    /// How far back the day a purchase came may be: a late invoice passes, a mistyped year does not. A bound against
    /// slips and no rule of the workshop's.
    /// </summary>
    public const int ReceivedMaxDaysBack = 180;

    private StockMovement()
    {
    }

    private StockMovement(
        Guid materialId,
        StockMovementKind kind,
        decimal amount,
        Unit unit,
        DateOnly occurredOn,
        int number,
        DateTimeOffset recordedAt,
        bool? onShelfAtCount,
        Guid? reversesId,
        string? reason)
    {
        MaterialId = materialId;
        Kind = kind;
        Amount = amount;
        Unit = unit;
        OccurredOn = occurredOn;
        Number = number;
        RecordedAt = recordedAt;
        OnShelfAtCount = onShelfAtCount;
        ReversesId = reversesId;
        Reason = reason;
    }

    public Guid MaterialId { get; private init; }

    public StockMovementKind Kind { get; private init; }

    /// <summary>What came in, more than zero, or what was counted, zero when the shelf is empty; in <see cref="Unit"/>.</summary>
    public decimal Amount { get; private init; }

    /// <summary>
    /// The material's unit when the row was written, copied as a rate is onto a work order (ADR 0003): a material whose
    /// every row was taken back may be given another unit, and the old rows still say what they said.
    /// </summary>
    public Unit Unit { get; private init; } = null!;

    /// <summary>The workshop's day a purchase came or a count was made; what a count has in it is told by it.</summary>
    public DateOnly OccurredOn { get; private init; }

    /// <summary>
    /// The row's number among its material's, 1, 2, 3… with no gap. The last one is the stock's revision: a page that
    /// did not see it is refused (Q.13).
    /// </summary>
    public int Number { get; private init; }

    public DateTimeOffset RecordedAt { get; private init; }

    /// <summary>
    /// Whether a purchase of the last count's own day, written after that count, was on the shelf when it was made, as
    /// the person who wrote it answered (task 6.2b); null when it was not asked (<see cref="MaterialStock.AsksIfOnShelf"/>).
    /// </summary>
    public bool? OnShelfAtCount { get; private init; }

    /// <summary>The row this one takes back, or null.</summary>
    public Guid? ReversesId { get; private init; }

    /// <summary>Why the row was taken back; set exactly on a row that takes one back.</summary>
    public string? Reason { get; private init; }

    public bool IsReversal => ReversesId is not null;

    /// <summary>
    /// <paramref name="amount"/> of the material came in on <paramref name="receivedOn"/>, today or a day before it.
    /// Neither the seller nor the price is asked: they belong to the debt and the cheque (task 6.3).
    /// <paramref name="onShelfAtCount"/> is given only where the stock asks it (<see cref="MaterialStock.AsksIfOnShelf"/>).
    /// </summary>
    public static Result<StockMovement> Purchase(
        Guid materialId,
        Unit unit,
        decimal amount,
        DateOnly receivedOn,
        int number,
        DateOnly today,
        DateTimeOffset recordedAt,
        bool? onShelfAtCount = null)
    {
        EnsureRow(materialId, unit, number);

        if (amount is <= 0 or > MaxAmount)
        {
            return InventoryErrors.AmountOutOfRange;
        }

        var quantity = Quantity.Create(amount, unit);
        if (quantity.IsFailure)
        {
            return quantity.Error;
        }

        if (receivedOn > today)
        {
            return InventoryErrors.ReceivedOnFuture;
        }

        if (receivedOn < today.AddDays(-ReceivedMaxDaysBack))
        {
            return InventoryErrors.ReceivedOnTooOld;
        }

        return new StockMovement(
            materialId, StockMovementKind.Purchase, amount, unit, receivedOn, number, recordedAt, onShelfAtCount, reversesId: null, reason: null);
    }

    /// <summary>
    /// <paramref name="amount"/> of the material is on the shelf <paramref name="today"/>, all of it. No other day is
    /// taken: a count is of what is there now, and the first one is the opening stock.
    /// </summary>
    public static Result<StockMovement> Count(
        Guid materialId, Unit unit, decimal amount, int number, DateOnly today, DateTimeOffset recordedAt)
    {
        EnsureRow(materialId, unit, number);

        if (amount is < 0 or > MaxAmount)
        {
            return InventoryErrors.CountOutOfRange;
        }

        var quantity = Quantity.Create(amount, unit);
        if (quantity.IsFailure)
        {
            return quantity.Error;
        }

        return new StockMovement(
            materialId, StockMovementKind.Count, amount, unit, today, number, recordedAt, onShelfAtCount: null, reversesId: null, reason: null);
    }

    /// <summary>
    /// Takes this row back with <paramref name="reason"/>: a row of its own beside this one, which never changes. The
    /// use case asks first that no other row took it back.
    /// </summary>
    public Result<StockMovement> TakeBack(string? reason, int number, DateTimeOffset recordedAt)
    {
        EnsureRow(MaterialId, Unit, number);

        // The moment comes from the clock, and the number after the last one: earlier than this row is a bug.
        if (recordedAt < RecordedAt || number <= Number)
        {
            throw new ArgumentOutOfRangeException(nameof(recordedAt), recordedAt, "A row is not taken back before it is written.");
        }

        if (IsReversal)
        {
            return InventoryErrors.MovementReversed;
        }

        var why = reason?.Trim();
        if (string.IsNullOrEmpty(why))
        {
            return InventoryErrors.ReasonRequired;
        }

        if (why.Length > ReasonMaxLength)
        {
            return InventoryErrors.ReasonTooLong;
        }

        return new StockMovement(MaterialId, Kind, Amount, Unit, OccurredOn, number, recordedAt, OnShelfAtCount, Id, why);
    }

    /// <summary>
    /// Whether this purchase was on the shelf when <paramref name="count"/> was made, so its amount is in the count's:
    /// it came on an earlier day, or on the same day and was written before it. Of a count of its own day written
    /// before it, <see cref="OnShelfAtCount"/> says it.
    /// </summary>
    internal bool IsIn(StockMovement count) =>
        OccurredOn < count.OccurredOn || (OccurredOn == count.OccurredOn && Number < count.Number);

    /// <summary>Whether this purchase was written after <paramref name="count"/>, on whose day it came.</summary>
    internal bool FollowsOnTheDayOf(StockMovement count) => OccurredOn == count.OccurredOn && Number > count.Number;

    private static void EnsureRow(Guid materialId, Unit unit, int number)
    {
        ArgumentNullException.ThrowIfNull(unit);

        if (materialId == Guid.Empty)
        {
            throw new ArgumentException("A row names its material.", nameof(materialId));
        }

        if (number < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(number), number, "A row's number starts at 1.");
        }
    }
}
