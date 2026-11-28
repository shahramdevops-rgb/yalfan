using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.AddPart;

/// <summary>
/// One more part of a model, at the end of its side (ADR 0033). An outside part names its kind
/// of work (<see cref="StageId"/>); an inside part names none. The side never changes afterwards.
/// </summary>
public sealed record AddPartCommand(Guid ProductId, string? Name, PartPlace? Place, Guid? StageId);

public sealed class AddPartValidator : AbstractValidator<AddPartCommand>
{
    public AddPartValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(ProductPart.NameMaxLength);
        RuleFor(command => command.Place).NotNull().IsInEnum();
    }
}

/// <summary>Answers the model's parts after the new one, in their order, so the page shows the list as saved.</summary>
internal sealed class AddPartHandler(IAppDbContext db) : ICommandHandler<AddPartCommand, IReadOnlyList<PartSummary>>
{
    public async Task<Result<IReadOnlyList<PartSummary>>> Handle(AddPartCommand command, CancellationToken cancellationToken)
    {
        var productIsActive = await ModelParts.ProductIsActiveAsync(db, command.ProductId, cancellationToken);
        if (productIsActive is null)
        {
            return ProductionErrors.ProductNotFound;
        }

        // Nothing new is made of a deactivated model (ADR 0023).
        if (productIsActive is false)
        {
            return ProductionErrors.ProductInactive;
        }

        var parts = await ModelParts.LoadAsync(db, command.ProductId, cancellationToken);
        var added = ProductPart.Add(parts, command.ProductId, command.Name, command.Place!.Value, command.StageId);
        if (added.IsFailure)
        {
            return added.Error;
        }

        // Only an outside part names a stage, and the Domain has checked that it does.
        if (added.Value.StageId is { } stageId)
        {
            var stage = await ModelParts.CheckNewStageAsync(db, stageId, cancellationToken);
            if (stage.IsFailure)
            {
                return stage.Error;
            }
        }

        db.ProductParts.Add(added.Value);
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelParts.InOrderAsync(db, command.ProductId, cancellationToken));
    }
}
