using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.ChangeProductionOrder;

/// <summary>
/// The pieces of an open order, saved from its page as a whole, with the <see cref="Revision"/> the
/// page was showing (ADR 0034, ADR 0080). The model never changes, and the pieces no longer change once
/// work orders were issued from it (ADR 0003).
/// </summary>
public sealed record ChangeProductionOrderCommand(Guid Id, int? Revision, IReadOnlyList<OrderLineRequest>? Lines);

public sealed class ChangeProductionOrderValidator : AbstractValidator<ChangeProductionOrderCommand>
{
    public ChangeProductionOrderValidator()
    {
        RuleFor(command => command.Revision).Revision();
        RuleFor(command => command.Lines).Lines();
    }
}

internal sealed class ChangeProductionOrderHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<ChangeProductionOrderCommand, ProductionOrderDetails>
{
    public async Task<Result<ProductionOrderDetails>> Handle(ChangeProductionOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await ProductionOrderRecords.LoadAsync(db, command.Id, cancellationToken);
        if (order is null)
        {
            return ProductionErrors.OrderNotFound;
        }

        var pieces = ProductionOrderRules.Pieces(command.Lines);

        // Only a size new to the order is checked: a line made before the model had any size stays, and
        // its number may be corrected (ADR 0080).
        var newSizes = pieces
            .Where(each => order.Lines.All(line => line.SizeId != each.SizeId))
            .Select(each => each.SizeId)
            .ToList();

        // "Started" is read from the work orders, never stored (ADR 0034 point 8): once any was
        // issued, the pieces no longer change. An issue at the same moment raises the order's
        // revision, so this save then changes nothing (ADR 0003).
        var started = await ProductionOrderRecords.IsStartedAsync(db, order.Id, cancellationToken);

        // The Domain first: a stale page or a closed order is the answer, whatever the sizes are.
        var changed = order.Change(command.Revision!.Value, pieces, started);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        if (newSizes.Count > 0)
        {
            // A new size is new work, and nothing new is made of a deactivated model (ADR 0023).
            if (await ProductionOrderRecords.ProductIsActiveAsync(db, order.ProductId, cancellationToken) is false)
            {
                return ProductionErrors.ProductInactive;
            }

            var checkedSizes = await ProductionOrderRecords.CheckNewSizesAsync(db, order.ProductId, newSizes, cancellationToken);
            if (checkedSizes.IsFailure)
            {
                return checkedSizes.Error;
            }
        }

        var saved = await ProductionOrderRules.SaveAsync(db, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return await ProductionOrderRecords.DetailsAsync(db, order, clock.Today, cancellationToken);
    }
}
