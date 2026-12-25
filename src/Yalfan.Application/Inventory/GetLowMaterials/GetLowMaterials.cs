using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Inventory.GetLowMaterials;

/// <summary>
/// «رو به اتمام» (task 6.2, ADR 0004): every material in use whose stock is below its low level, by name, all of them,
/// since one hidden is the one the list is there for. One never counted is not here, because what there is of it is not
/// known.
/// </summary>
public sealed record GetLowMaterialsQuery;

internal sealed class GetLowMaterialsHandler(IAppDbContext db) : IQueryHandler<GetLowMaterialsQuery, IReadOnlyList<MaterialInStock>>
{
    public async Task<Result<IReadOnlyList<MaterialInStock>>> Handle(GetLowMaterialsQuery query, CancellationToken cancellationToken)
    {
        var watched = await db.Materials.AsNoTracking()
            .Where(material => material.IsActive && material.LowLevel != null)
            .OrderBy(material => material.Name)
            .ToListAsync(cancellationToken);

        var low = (await StockRecords.WithStockAsync(db, watched, cancellationToken))
            .Where(each => each.Stock.IsBelow(each.Material.LowLevel))
            .Select(each => MaterialInStock.Of(each.Material, each.Stock))
            .ToList();

        return Result.Success<IReadOnlyList<MaterialInStock>>(low);
    }
}
