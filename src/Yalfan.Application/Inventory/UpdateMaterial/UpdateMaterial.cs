using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.UpdateMaterial;

/// <summary>
/// Saves a material's page, all three fields together, because the low level is read in the unit. The last save
/// stands, as in the other lists (Q.13): it holds no count and no money.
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

        var described = material.Describe(command.Name, command.Unit, command.LowLevel);
        if (described.IsFailure)
        {
            return described.Error;
        }

        if (await MaterialNames.TakenAsync(db, material.Name, material.Id, cancellationToken))
        {
            return InventoryErrors.NameTaken;
        }

        await db.SaveChangesAsync(cancellationToken);

        return MaterialDetails.Of(material);
    }
}
