using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>One bag asked for in a request: the variant and how many pieces.</summary>
public sealed record OrderLineRequest(Guid? VariantId, int? Quantity);

/// <summary>
/// The checks of an order's lines and revision that need no database, shared by opening and
/// changing it, so the panel gets each wrong field by name before the Domain is asked.
/// </summary>
internal static class ProductionOrderRules
{
    public static void Lines<T>(this IRuleBuilder<T, IReadOnlyList<OrderLineRequest>?> rule) =>
        rule
            .NotEmpty().WithErrorCode(ProductionErrors.OrderBagsRequired.Code)
            .Must(lines => lines is null || lines.Count <= ProductionOrder.MaxLines)
            .Must(lines => lines is null || EachBagOnce(lines)).WithErrorCode(ProductionErrors.OrderBagDuplicate.Code)
            .ForEach(line => line.ChildRules(each =>
            {
                each.RuleFor(l => l.VariantId).NotEmpty();
                each.RuleFor(l => l.Quantity).NotNull().InclusiveBetween(1, ProductionOrder.MaxQuantity);
            }));

    public static void Revision<T>(this IRuleBuilder<T, int?> rule) => rule.NotNull().GreaterThan(0);

    /// <summary>The lines as the Domain takes them; the validator has made sure every value is there.</summary>
    public static List<OrderedBag> Bags(IReadOnlyList<OrderLineRequest>? lines) =>
        (lines ?? []).Select(line => new OrderedBag(line.VariantId!.Value, line.Quantity!.Value)).ToList();

    /// <summary>
    /// Saves a change to an order. Another save of the same order since it was loaded moved its
    /// revision in the database, so this one changes nothing and says so (ADR 0034).
    /// </summary>
    public static async Task<Result> SaveAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ProductionErrors.OrderChanged;
        }
    }

    private static bool EachBagOnce(IReadOnlyList<OrderLineRequest> lines)
    {
        var ids = lines.Where(line => line.VariantId is not null).Select(line => line.VariantId).ToList();
        return ids.Distinct().Count() == ids.Count;
    }
}
