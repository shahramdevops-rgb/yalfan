using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog;

/// <summary>
/// Checks what a model's request names that is another row: its category, which must exist and be
/// active, because a deactivated one is not used for new work (ADR 0022), and its name, which no other
/// model may have. A product keeps only ids, so the check cannot be left to the Domain.
/// </summary>
internal static class CatalogReferences
{
    /// <summary>The model's category, when it has one: it must exist and be active.</summary>
    public static async Task<Result> CheckCategoryAsync(IAppDbContext db, Guid? categoryId, CancellationToken cancellationToken)
    {
        if (categoryId is not { } id)
        {
            return Result.Success();
        }

        var isActive = await db.Categories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => (bool?)c.IsActive)
            .SingleOrDefaultAsync(cancellationToken);

        return isActive switch
        {
            null => CatalogErrors.CategoryNotFound,
            false => CatalogErrors.CategoryInactive,
            true => Result.Success(),
        };
    }

    /// <summary>Whether another model has this Persian name; <paramref name="exceptId"/> is the model being renamed.</summary>
    public static Task<bool> ProductNameTakenAsync(
        IAppDbContext db,
        string persianName,
        Guid? exceptId,
        CancellationToken cancellationToken) =>
        db.Products.AnyAsync(
            p => p.Id != exceptId && p.Translations.Any(t => t.Locale == Locale.Fa && t.Name == persianName),
            cancellationToken);
}
