using FluentValidation;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory;

/// <summary>
/// The checks of a material's fields, for the form that adds one and for its page. The Domain checks them again;
/// here they name the field, so the panel shows each beside its own.
/// </summary>
internal static class MaterialRules
{
    public static IRuleBuilderOptions<T, string?> MustBeMaterialName<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.NotEmpty().MaximumLength(Material.NameMaxLength);

    public static IRuleBuilderOptions<T, string?> MustBeMaterialUnit<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Must(code => MaterialUnits.Find(code) is not null).WithErrorCode(InventoryErrors.UnitUnknown.Code);

    /// <summary>In the range, and no finer than the unit is divided: 2.5 metres, never 2.5 pieces.</summary>
    public static IRuleBuilderOptions<T, decimal?> MustBeLowLevelIn<T>(
        this IRuleBuilderInitial<T, decimal?> rule,
        Func<T, string?> unit) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(level => level is null or (> 0 and <= Material.MaxLowLevel))
            .WithErrorCode(InventoryErrors.LowLevelOutOfRange.Code)
            .Must((command, level) => MaterialUnits.Find(unit(command)) is not { } known || Material.CheckLowLevel(level, known).IsSuccess)
            .WithErrorCode(QuantityErrors.TooPrecise.Code);
}
