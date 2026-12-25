using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.CreateMaterial;

public sealed record CreateMaterialCommand(string? Name, string? Unit, decimal? LowLevel);

public sealed class CreateMaterialValidator : AbstractValidator<CreateMaterialCommand>
{
    public CreateMaterialValidator()
    {
        RuleFor(command => command.Name).MustBeMaterialName();
        RuleFor(command => command.Unit).MustBeMaterialUnit();
        RuleFor(command => command.LowLevel).MustBeLowLevelIn(command => command.Unit);
    }
}

internal sealed class CreateMaterialHandler(IAppDbContext db) : ICommandHandler<CreateMaterialCommand, MaterialDetails>
{
    public async Task<Result<MaterialDetails>> Handle(CreateMaterialCommand command, CancellationToken cancellationToken)
    {
        var created = Material.Create(command.Name, command.Unit, command.LowLevel);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var material = created.Value;
        if (await MaterialNames.TakenAsync(db, material.Name, exceptId: null, cancellationToken))
        {
            return InventoryErrors.NameTaken;
        }

        db.Materials.Add(material);
        await db.SaveChangesAsync(cancellationToken);

        return MaterialDetails.Of(material);
    }
}
