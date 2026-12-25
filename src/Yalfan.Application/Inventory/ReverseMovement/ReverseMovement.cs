using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.ReverseMovement;

/// <summary>
/// A purchase or a count taken back, with why and the stock's revision the page was showing (task 6.2, ADR 0004). Both
/// rows stay. A purchase taken back that came before the last count leaves the stock as it was counted.
/// </summary>
public sealed record ReverseMovementCommand(Guid MaterialId, Guid MovementId, int? Revision, string? Reason);

public sealed class ReverseMovementValidator : AbstractValidator<ReverseMovementCommand>
{
    public ReverseMovementValidator()
    {
        RuleFor(command => command.Revision).StockRevision();
        RuleFor(command => command.Reason).NotEmpty().MaximumLength(StockMovement.ReasonMaxLength);
    }
}

/// <summary>
/// Every staff role, unlike an entry in a contractor's account (ADR 0039): no money moves by it, and the row stays with
/// its reason (the developer, 1405/10/05). The audit records who.
/// </summary>
internal sealed class ReverseMovementHandler(IAppDbContext db, IClock clock) : ICommandHandler<ReverseMovementCommand, MaterialStockDetails>
{
    public async Task<Result<MaterialStockDetails>> Handle(ReverseMovementCommand command, CancellationToken cancellationToken)
    {
        // Asked before the page is checked, never after it, as in the account (ADR 0039 point 13): the row that took this
        // one back has moved the revision read below, so a stale page is told the stock changed and loads it again.
        var isTakenBack = await db.StockMovements.AnyAsync(movement => movement.ReversesId == command.MovementId, cancellationToken);

        if (!await db.Materials.AnyAsync(material => material.Id == command.MaterialId, cancellationToken))
        {
            return InventoryErrors.MaterialNotFound;
        }

        // No unit is asked: the one to take back names its own, and a row that stands holds the material's.
        var revision = command.Revision!.Value;
        if (await StockRecords.RevisionAsync(db, command.MaterialId, cancellationToken) != revision)
        {
            return InventoryErrors.StockChanged;
        }

        // Another material's row is not found: a material's page reaches only its own.
        var movement = await db.StockMovements.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == command.MovementId && x.MaterialId == command.MaterialId, cancellationToken);
        if (movement is null)
        {
            return InventoryErrors.MovementNotFound;
        }

        if (isTakenBack)
        {
            return InventoryErrors.MovementReversed;
        }

        var reversal = movement.TakeBack(command.Reason, revision + 1, clock.UtcNow);

        return reversal.IsFailure ? reversal.Error : await StockRecords.SaveAsync(db, reversal.Value, cancellationToken);
    }
}
