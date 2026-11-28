using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.ChangePartStage;

/// <summary>
/// Gives an outside part another kind of work (ADR 0033), when it was chosen wrongly or the
/// work changed. An inside part has none and is refused.
/// </summary>
public sealed record ChangePartStageCommand(Guid ProductId, Guid PartId, Guid? StageId);

public sealed class ChangePartStageValidator : AbstractValidator<ChangePartStageCommand>
{
    public ChangePartStageValidator()
    {
        RuleFor(command => command.StageId).NotEmpty();
    }
}

internal sealed class ChangePartStageHandler(IAppDbContext db)
    : ICommandHandler<ChangePartStageCommand, IReadOnlyList<PartSummary>>
{
    public async Task<Result<IReadOnlyList<PartSummary>>> Handle(ChangePartStageCommand command, CancellationToken cancellationToken)
    {
        var parts = await ModelParts.LoadAsync(db, command.ProductId, cancellationToken);
        var part = parts.SingleOrDefault(p => p.Id == command.PartId);
        if (part is null)
        {
            return ProductionErrors.PartNotFound;
        }

        var stageId = command.StageId!.Value;

        // Only a newly chosen stage must be active: saving the part's own stage again, after the
        // stage was deactivated, changes nothing and is not refused (ADR 0022).
        if (part.Place == PartPlace.Outside && part.StageId != stageId)
        {
            var stage = await ModelParts.CheckNewStageAsync(db, stageId, cancellationToken);
            if (stage.IsFailure)
            {
                return stage.Error;
            }
        }

        var changed = part.ChangeStage(stageId);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelParts.InOrderAsync(db, command.ProductId, cancellationToken));
    }
}
