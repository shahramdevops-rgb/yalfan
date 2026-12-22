using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.SetPatternFabric;

/// <summary>
/// What one of a model's bags in the store is made of, picked from the fabric list, or nothing, the store
/// then saying nothing (task 11.4i). Asked when its photos are put in, and changed whenever.
/// </summary>
public sealed record SetPatternFabricCommand(Guid ProductId, Guid PatternId, Guid? FabricId);

internal sealed class SetPatternFabricHandler(IAppDbContext db) : ICommandHandler<SetPatternFabricCommand, IReadOnlyList<PatternDetails>>
{
    public async Task<Result<IReadOnlyList<PatternDetails>>> Handle(SetPatternFabricCommand command, CancellationToken cancellationToken)
    {
        var (productId, patternId, fabricId) = command;

        if (!await db.Products.AnyAsync(product => product.Id == productId, cancellationToken))
        {
            return CatalogErrors.ProductNotFound;
        }

        var pattern = await ModelPatterns.FindAsync(db, productId, patternId, cancellationToken);
        if (pattern is null)
        {
            return CatalogErrors.PatternNotFound;
        }

        // A fabric chosen anew must be on the list and switched on (ADR 0022); the one the bag has stays
        // when it has been switched off since, as a model keeps an old category.
        if (fabricId is { } id && id != pattern.FabricId)
        {
            var fabric = await db.Fabrics.AsNoTracking().SingleOrDefaultAsync(each => each.Id == id, cancellationToken);
            if (fabric is null)
            {
                return CatalogErrors.FabricNotFound;
            }

            if (!fabric.IsActive)
            {
                return CatalogErrors.FabricInactive;
            }
        }

        pattern.SetFabric(fabricId);
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelPatterns.InOrderAsync(db, productId, cancellationToken));
    }
}
