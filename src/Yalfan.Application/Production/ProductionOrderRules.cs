using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>
/// The pieces of one size asked for in a request (ADR 0080); <paramref name="SizeId"/> is left out when
/// the model has no sizes.
/// </summary>
public sealed record OrderLineRequest(Guid? SizeId, int? Quantity);

/// <summary>
/// The checks of an order's lines and revision that need no database, shared by opening and
/// changing it, so the panel gets each wrong field by name before the Domain is asked.
/// </summary>
internal static class ProductionOrderRules
{
    public static void Lines<T>(this IRuleBuilder<T, IReadOnlyList<OrderLineRequest>?> rule) =>
        rule
            .NotEmpty().WithErrorCode(ProductionErrors.OrderPiecesRequired.Code)
            .Must(lines => lines is null || lines.Count <= ProductionOrder.MaxLines)
            .Must(lines => lines is null || EachSizeOnce(lines)).WithErrorCode(ProductionErrors.OrderSizeDuplicate.Code)
            .ForEach(line => line.ChildRules(each =>
            {
                each.RuleFor(l => l.SizeId).NotEqual(Guid.Empty);
                each.RuleFor(l => l.Quantity).NotNull().InclusiveBetween(1, ProductionOrder.MaxQuantity);
            }));

    public static void Revision<T>(this IRuleBuilder<T, int?> rule) => rule.NotNull().GreaterThan(0);

    /// <summary>The lines as the Domain takes them; the validator has made sure every value is there.</summary>
    public static List<OrderedPieces> Pieces(IReadOnlyList<OrderLineRequest>? lines) =>
        (lines ?? []).Select(line => new OrderedPieces(line.SizeId, line.Quantity!.Value)).ToList();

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

    /// <summary>Each size on one line, and at most one line with none.</summary>
    private static bool EachSizeOnce(IReadOnlyList<OrderLineRequest> lines) =>
        lines.Select(line => line.SizeId).Distinct().Count() == lines.Count;
}
