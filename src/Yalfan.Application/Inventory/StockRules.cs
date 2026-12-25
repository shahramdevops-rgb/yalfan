using FluentValidation;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory;

/// <summary>
/// The checks of a stock row that need no database, shared by its use cases. The Domain checks them again; here they
/// name the field, so the page shows each beside its own.
/// </summary>
internal static class StockRules
{
    /// <summary>The number of the last row the page was showing, 0 before the first (Q.13).</summary>
    public static void StockRevision<T>(this IRuleBuilder<T, int?> rule) => rule.NotNull().GreaterThanOrEqualTo(0);

    /// <summary>What came in: more than zero, and no finer than the unit is divided.</summary>
    public static void PurchaseAmountIn<T>(this IRuleBuilderInitial<T, decimal?> rule, Func<T, string?> unit) =>
        rule.Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(amount => amount is > 0 and <= StockMovement.MaxAmount)
            .WithErrorCode(InventoryErrors.AmountOutOfRange.Code)
            .Must((command, amount) => Fits(amount, unit(command)))
            .WithErrorCode(QuantityErrors.TooPrecise.Code);

    /// <summary>What is on the shelf: zero when it is empty, and no finer than the unit is divided.</summary>
    public static void CountAmountIn<T>(this IRuleBuilderInitial<T, decimal?> rule, Func<T, string?> unit) =>
        rule.Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(amount => amount is >= 0 and <= StockMovement.MaxAmount)
            .WithErrorCode(InventoryErrors.CountOutOfRange.Code)
            .Must((command, amount) => Fits(amount, unit(command)))
            .WithErrorCode(QuantityErrors.TooPrecise.Code);

    /// <summary>An unknown unit is told beside the unit alone.</summary>
    private static bool Fits(decimal? amount, string? unit) =>
        MaterialUnits.Find(unit) is not { } known || Quantity.Create(amount!.Value, known).IsSuccess;
}
