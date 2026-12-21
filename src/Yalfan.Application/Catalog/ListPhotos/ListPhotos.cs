using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.ListPhotos;

/// <summary>Every photo of a model, of each fabric and colour, in the operator's order (ADR 0067).</summary>
public sealed record ListPhotosQuery(Guid ProductId);

internal sealed class ListPhotosHandler(IAppDbContext db) : IQueryHandler<ListPhotosQuery, IReadOnlyList<PhotoDetails>>
{
    public async Task<Result<IReadOnlyList<PhotoDetails>>> Handle(ListPhotosQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Products.AnyAsync(product => product.Id == query.ProductId, cancellationToken))
        {
            return CatalogErrors.ProductNotFound;
        }

        return Result.Success(await ModelPhotos.InOrderAsync(db, query.ProductId, cancellationToken));
    }
}
