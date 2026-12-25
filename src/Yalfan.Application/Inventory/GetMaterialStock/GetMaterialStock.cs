using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.GetMaterialStock;

/// <summary>What there is of a material and every row it comes from (task 6.2, ADR 0004).</summary>
public sealed record GetMaterialStockQuery(Guid MaterialId);

internal sealed class GetMaterialStockHandler(IAppDbContext db) : IQueryHandler<GetMaterialStockQuery, MaterialStockDetails>
{
    public async Task<Result<MaterialStockDetails>> Handle(GetMaterialStockQuery query, CancellationToken cancellationToken) =>
        await StockRecords.UnitAsync(db, query.MaterialId, cancellationToken) is { } unit
            ? await StockRecords.StockAsync(db, query.MaterialId, unit, cancellationToken)
            : InventoryErrors.MaterialNotFound;
}
