using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.ListPatterns;

/// <summary>Every bag of a model in the store, each with its photos in the operator's order (task 11.4i, ADR 0067).</summary>
public sealed record ListPatternsQuery(Guid ProductId);

internal sealed class ListPatternsHandler(IAppDbContext db) : IQueryHandler<ListPatternsQuery, IReadOnlyList<PatternDetails>>
{
    public async Task<Result<IReadOnlyList<PatternDetails>>> Handle(ListPatternsQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Products.AnyAsync(product => product.Id == query.ProductId, cancellationToken))
        {
            return CatalogErrors.ProductNotFound;
        }

        return Result.Success(await ModelPatterns.InOrderAsync(db, query.ProductId, cancellationToken));
    }
}
