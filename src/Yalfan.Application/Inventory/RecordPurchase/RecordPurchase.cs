using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.RecordPurchase;

/// <summary>
/// «خریدیم» (task 6.2, ADR 0004): so much of a material came in, on the day it came, in the unit and with the stock's
/// revision the page was showing. One that came before the last count is in that count already, so it does not raise
/// the stock, only what was used until it. One of that count's own day says whether it was on the shelf then
/// (<paramref name="OnShelfAtCount"/>, task 6.2b); of any other day the answer is not asked, and not kept if sent.
/// </summary>
public sealed record RecordPurchaseCommand(
    Guid MaterialId, int? Revision, string? Unit, decimal? Amount, DateOnly? ReceivedOn, bool? OnShelfAtCount);

public sealed class RecordPurchaseValidator : AbstractValidator<RecordPurchaseCommand>
{
    public RecordPurchaseValidator()
    {
        RuleFor(command => command.Revision).StockRevision();
        RuleFor(command => command.Unit).MustBeMaterialUnit();
        RuleFor(command => command.Amount).PurchaseAmountIn(command => command.Unit);
        RuleFor(command => command.ReceivedOn).NotNull();
    }
}

internal sealed class RecordPurchaseHandler(IAppDbContext db, IClock clock) : ICommandHandler<RecordPurchaseCommand, MaterialStockDetails>
{
    public async Task<Result<MaterialStockDetails>> Handle(RecordPurchaseCommand command, CancellationToken cancellationToken)
    {
        var revision = command.Revision!.Value;
        var unit = await StockRecords.CheckPageAsync(db, command.MaterialId, command.Unit, revision, cancellationToken);
        if (unit.IsFailure)
        {
            return unit.Error;
        }

        // A row written since the page was checked takes this one's number, so the save is refused, never misjudged.
        var stock = await StockRecords.ReckonAsync(db, command.MaterialId, cancellationToken);
        var receivedOn = command.ReceivedOn!.Value;
        var asked = stock.AsksIfOnShelf(receivedOn);

        var purchase = StockMovement.Purchase(
            command.MaterialId,
            unit.Value,
            command.Amount!.Value,
            receivedOn,
            revision + 1,
            clock.Today,
            clock.UtcNow,
            asked ? command.OnShelfAtCount : null);
        if (purchase.IsFailure)
        {
            return purchase.Error;
        }

        return asked && command.OnShelfAtCount is null
            ? InventoryErrors.OnShelfUnanswered
            : await StockRecords.SaveAsync(db, purchase.Value, cancellationToken);
    }
}
