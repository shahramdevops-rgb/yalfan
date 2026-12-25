using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.SetMaterialActive;

/// <summary>Deactivates a material the workshop no longer buys, or activates it again (ADR 0022).</summary>
public sealed record SetMaterialActiveCommand(Guid Id, bool IsActive);

internal sealed class SetMaterialActiveHandler(IAppDbContext db) : ICommandHandler<SetMaterialActiveCommand, MaterialDetails>
{
    public async Task<Result<MaterialDetails>> Handle(SetMaterialActiveCommand command, CancellationToken cancellationToken)
    {
        var material = await db.Materials.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (material is null)
        {
            return InventoryErrors.MaterialNotFound;
        }

        if (command.IsActive)
        {
            material.Activate();
        }
        else
        {
            material.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);

        return MaterialDetails.Of(material);
    }
}
