using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.ListParts;

/// <summary>
/// Every part of one model, switched-off ones included, so the model's page shows them greyed
/// in place (ADR 0022); a picker for new work leaves them out itself.
/// </summary>
public sealed record ListPartsQuery(Guid ProductId);

internal sealed class ListPartsHandler(IAppDbContext db) : IQueryHandler<ListPartsQuery, IReadOnlyList<PartSummary>>
{
    public async Task<Result<IReadOnlyList<PartSummary>>> Handle(ListPartsQuery query, CancellationToken cancellationToken)
    {
        if (await ModelParts.ProductIsActiveAsync(db, query.ProductId, cancellationToken) is null)
        {
            return ProductionErrors.ProductNotFound;
        }

        return Result.Success(await ModelParts.InOrderAsync(db, query.ProductId, cancellationToken));
    }
}
