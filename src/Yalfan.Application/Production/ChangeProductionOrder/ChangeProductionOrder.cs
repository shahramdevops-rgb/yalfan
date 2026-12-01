using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.ChangeProductionOrder;

/// <summary>
/// The bags, their numbers and the due date of an open order, saved from its page as a whole,
/// with the <see cref="Revision"/> the page was showing (ADR 0034). The model never changes, and
/// the bags no longer change once work orders were issued from it (ADR 0003).
/// </summary>
public sealed record ChangeProductionOrderCommand(Guid Id, int? Revision, IReadOnlyList<OrderLineRequest>? Lines, DateOnly? DueOn);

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

        var bags = ProductionOrderRules.Bags(command.Lines);

        // Only a bag new to the order must be usable: one switched off after it was put on the
        // order stays, so saving the due date never fails on it (as a model's category, ADR 0022).
        var newBags = bags
            .Where(bag => order.Lines.All(line => line.VariantId != bag.VariantId))
            .Select(bag => bag.VariantId)
            .ToList();

        // "Started" is read from the work orders, never stored (ADR 0034 point 8): once any was
        // issued, only the due date may change. An issue at the same moment raises the order's
        // revision, so this save then changes nothing (ADR 0003).
        var started = await ProductionOrderRecords.IsStartedAsync(db, order.Id, cancellationToken);

        // The Domain first: a stale page or a closed order is the answer, whatever the bags are.
        var changed = order.Change(command.Revision!.Value, bags, command.DueOn, clock.Today, started);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        if (newBags.Count > 0)
        {
            // A new bag is new work, and nothing new is made of a deactivated model (ADR 0023).
            if (await ProductionOrderRecords.ProductIsActiveAsync(db, order.ProductId, cancellationToken) is false)
            {
                return ProductionErrors.ProductInactive;
            }

            var checkedBags = await ProductionOrderRecords.CheckNewBagsAsync(db, order.ProductId, newBags, cancellationToken);
            if (checkedBags.IsFailure)
            {
                return checkedBags.Error;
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
