using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.SetPartActive;

/// <summary>
/// Switches a part off, or on again (ADR 0033). A switched-off part keeps its place, so switching
/// it on puts it back where it was; it is refused when an active part has taken its name since.
/// A part on the wrong side is switched off and added again on the right one.
/// </summary>
public sealed record SetPartActiveCommand(Guid ProductId, Guid PartId, bool IsActive);

internal sealed class SetPartActiveHandler(IAppDbContext db) : ICommandHandler<SetPartActiveCommand, IReadOnlyList<PartSummary>>
{
    public async Task<Result<IReadOnlyList<PartSummary>>> Handle(SetPartActiveCommand command, CancellationToken cancellationToken)
    {
        var parts = await ModelParts.LoadAsync(db, command.ProductId, cancellationToken);
        var part = parts.SingleOrDefault(p => p.Id == command.PartId);
        if (part is null)
        {
            return ProductionErrors.PartNotFound;
        }

        if (command.IsActive)
        {
            var activated = part.Activate(parts);
            if (activated.IsFailure)
            {
                return activated.Error;
            }
        }
        else
        {
            part.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelParts.InOrderAsync(db, command.ProductId, cancellationToken));
    }
}
