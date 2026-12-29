using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.SetPatternSoldOut;

/// <summary>
/// Says one of a model's bags in the store is sold out, or can be bought again (task 11.7b, ADR 0098). Every staff
/// role may, as for the rest of the store's bags: whoever sells the last one says so at once.
/// </summary>
public sealed record SetPatternSoldOutCommand(Guid ProductId, Guid PatternId, bool IsSoldOut);

internal sealed class SetPatternSoldOutHandler(IAppDbContext db) : ICommandHandler<SetPatternSoldOutCommand, IReadOnlyList<PatternDetails>>
{
    public async Task<Result<IReadOnlyList<PatternDetails>>> Handle(SetPatternSoldOutCommand command, CancellationToken cancellationToken)
    {
        var (productId, patternId, isSoldOut) = command;

        if (!await db.Products.AnyAsync(product => product.Id == productId, cancellationToken))
        {
            return CatalogErrors.ProductNotFound;
        }

        var pattern = await ModelPatterns.FindAsync(db, productId, patternId, cancellationToken);
        if (pattern is null)
        {
            return CatalogErrors.PatternNotFound;
        }

        pattern.SetSoldOut(isSoldOut);
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelPatterns.InOrderAsync(db, productId, cancellationToken));
    }
}
