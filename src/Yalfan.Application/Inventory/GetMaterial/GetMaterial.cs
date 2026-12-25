using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.GetMaterial;

public sealed record GetMaterialQuery(Guid Id);

internal sealed class GetMaterialHandler(IAppDbContext db) : IQueryHandler<GetMaterialQuery, MaterialDetails>
{
    public async Task<Result<MaterialDetails>> Handle(GetMaterialQuery query, CancellationToken cancellationToken)
    {
        var material = await db.Materials.AsNoTracking().SingleOrDefaultAsync(x => x.Id == query.Id, cancellationToken);

        return material is null ? InventoryErrors.MaterialNotFound : MaterialDetails.Of(material);
    }
}
