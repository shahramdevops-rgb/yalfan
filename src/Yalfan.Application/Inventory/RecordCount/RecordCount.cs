using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.RecordCount;

/// <summary>
/// «شمردیم» (task 6.2, ADR 0004): so much of a material is on the shelf now, all of it, in the unit and with the
/// stock's revision the page was showing. The stock becomes it, and the first one is the opening stock.
/// </summary>
public sealed record RecordCountCommand(Guid MaterialId, int? Revision, string? Unit, decimal? Amount);

public sealed class RecordCountValidator : AbstractValidator<RecordCountCommand>
{
    public RecordCountValidator()
    {
        RuleFor(command => command.Revision).StockRevision();
        RuleFor(command => command.Unit).MustBeMaterialUnit();
        RuleFor(command => command.Amount).CountAmountIn(command => command.Unit);
    }
}

internal sealed class RecordCountHandler(IAppDbContext db, IClock clock) : ICommandHandler<RecordCountCommand, MaterialStockDetails>
{
    public async Task<Result<MaterialStockDetails>> Handle(RecordCountCommand command, CancellationToken cancellationToken)
    {
        var revision = command.Revision!.Value;
        var unit = await StockRecords.CheckPageAsync(db, command.MaterialId, command.Unit, revision, cancellationToken);
        if (unit.IsFailure)
        {
            return unit.Error;
        }

        var count = StockMovement.Count(command.MaterialId, unit.Value, command.Amount!.Value, revision + 1, clock.Today, clock.UtcNow);

        return count.IsFailure ? count.Error : await StockRecords.SaveAsync(db, count.Value, cancellationToken);
    }
}
