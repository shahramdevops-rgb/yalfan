using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.UpdateMaterial;

/// <summary>
/// Saves a material's page, all three fields together, because the low level is read in the unit. The last save
/// stands, as in the other lists (Q.13): it holds no count and no money. The unit alone is held once a purchase or a
/// count stands in it (task 6.2): changed, 50 metres would read as 50 rolls.
/// </summary>
public sealed record UpdateMaterialCommand(Guid Id, string? Name, string? Unit, decimal? LowLevel);

public sealed class UpdateMaterialValidator : AbstractValidator<UpdateMaterialCommand>
{
    public UpdateMaterialValidator()
    {
        RuleFor(command => command.Name).MustBeMaterialName();
        RuleFor(command => command.Unit).MustBeMaterialUnit();
        RuleFor(command => command.LowLevel).MustBeLowLevelIn(command => command.Unit);
    }
}

internal sealed class UpdateMaterialHandler(IAppDbContext db) : ICommandHandler<UpdateMaterialCommand, MaterialDetails>
{
    public async Task<Result<MaterialDetails>> Handle(UpdateMaterialCommand command, CancellationToken cancellationToken)
    {
        var material = await db.Materials.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (material is null)
        {
            return InventoryErrors.MaterialNotFound;
        }

        var changesUnit = material.Unit.Code != command.Unit;
        if (changesUnit && await StockRecords.AnyStandingAsync(db, material.Id, cancellationToken))
        {
            return InventoryErrors.UnitInUse;
        }

        var described = material.Describe(command.Name, command.Unit, command.LowLevel);
        if (described.IsFailure)
        {
            return described.Error;
        }

        if (await MaterialNames.TakenAsync(db, material.Name, material.Id, cancellationToken))
        {
            return InventoryErrors.NameTaken;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (changesUnit)
        {
            // A row written at the same moment stands in the old unit, and the table's trigger refused this change;
            // anything else is a bug and is thrown.
            if (await StockRecords.AnyStandingAsync(db, material.Id, cancellationToken))
            {
                return InventoryErrors.UnitInUse;
            }

            throw;
        }

        return MaterialDetails.Of(material);
    }
}
