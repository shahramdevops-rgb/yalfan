using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>
/// A part of a model as the panel shows it (ADR 0033). <paramref name="Stage"/> is the kind of
/// work of an outside part, null for an inside one; it carries its own active flag, so a part
/// whose stage was deactivated since can say so (ADR 0022).
/// </summary>
public sealed record PartSummary(Guid Id, string Name, PartPlace Place, StageSummary? Stage, bool IsActive);

/// <summary>The parts of a model, read and changed in one place, so every answer lists them the same way.</summary>
internal static class ModelParts
{
    /// <summary>
    /// Every part of the model, switched-off ones included, tracked so a rule can change them:
    /// the rules that need the model's other parts take all of them (ProductPart).
    /// </summary>
    public static Task<List<ProductPart>> LoadAsync(IAppDbContext db, Guid productId, CancellationToken cancellationToken) =>
        db.ProductParts.Where(part => part.ProductId == productId).ToListAsync(cancellationToken);

    /// <summary>
    /// Whether the model exists and is active; null when it does not exist. The parts belong to
    /// Production, the model to the catalog, so only its flag is read here.
    /// </summary>
    public static Task<bool?> ProductIsActiveAsync(IAppDbContext db, Guid productId, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking()
            .Where(product => product.Id == productId)
            .Select(product => (bool?)product.IsActive)
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Checks a stage newly chosen for an outside part: it must exist and be active, because
    /// nothing new is given out at a deactivated stage (ADR 0022). A stage chosen before it was
    /// deactivated stays on its parts.
    /// </summary>
    public static async Task<Result> CheckNewStageAsync(IAppDbContext db, Guid stageId, CancellationToken cancellationToken)
    {
        var isActive = await db.Stages.AsNoTracking()
            .Where(stage => stage.Id == stageId)
            .Select(stage => (bool?)stage.IsActive)
            .SingleOrDefaultAsync(cancellationToken);

        return isActive switch
        {
            null => ProductionErrors.StageNotFound,
            false => ProductionErrors.StageInactive,
            _ => Result.Success(),
        };
    }

    /// <summary>
    /// The model's parts as the panel lists them: outside first, then inside, each side in the
    /// order the operator dragged it (ProductPart.InOrder), with each outside part's stage.
    /// </summary>
    public static async Task<IReadOnlyList<PartSummary>> InOrderAsync(
        IAppDbContext db,
        Guid productId,
        CancellationToken cancellationToken)
    {
        var parts = await db.ProductParts.AsNoTracking()
            .Where(part => part.ProductId == productId)
            .ToListAsync(cancellationToken);

        var stageIds = parts.Select(part => part.StageId).OfType<Guid>().Distinct().ToList();
        var stages = await db.Stages.AsNoTracking()
            .Where(stage => stageIds.Contains(stage.Id))
            .Select(stage => new StageSummary(stage.Id, stage.Name, stage.IsActive))
            .ToDictionaryAsync(stage => stage.Id, cancellationToken);

        // Stages are never deleted, so the stage of a part is always found.
        return ProductPart.InOrder(parts)
            .Select(part => new PartSummary(
                part.Id,
                part.Name,
                part.Place,
                part.StageId is { } stageId ? stages[stageId] : null,
                part.IsActive))
            .ToList();
    }
}
