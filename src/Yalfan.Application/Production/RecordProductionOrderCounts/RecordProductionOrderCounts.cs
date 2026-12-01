using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.RecordProductionOrderCounts;

/// <summary>
/// The counts typed from the floor on an open order (task 2.8, ADR 0042): the pieces cut and the
/// bags ready, both sent as the page shows them, null for not typed yet, with the
/// <see cref="Revision"/> the page was showing. A started order takes them too. Any staff role
/// records them, as any enters the orders from the paper.
/// </summary>
public sealed record RecordProductionOrderCountsCommand(Guid Id, int? Revision, int? Cut, int? Ready);

public sealed class RecordProductionOrderCountsValidator : AbstractValidator<RecordProductionOrderCountsCommand>
{
    public RecordProductionOrderCountsValidator()
    {
        RuleFor(command => command.Revision).Revision();
        RuleFor(command => command.Cut).InclusiveBetween(0, ProductionOrder.MaxCount);
        RuleFor(command => command.Ready).InclusiveBetween(0, ProductionOrder.MaxCount);
    }
}

internal sealed class RecordProductionOrderCountsHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<RecordProductionOrderCountsCommand, ProductionOrderDetails>
{
    public async Task<Result<ProductionOrderDetails>> Handle(RecordProductionOrderCountsCommand command, CancellationToken cancellationToken)
    {
        var order = await ProductionOrderRecords.LoadAsync(db, command.Id, cancellationToken);
        if (order is null)
        {
            return ProductionErrors.OrderNotFound;
        }

        var recorded = order.RecordCounts(command.Revision!.Value, command.Cut, command.Ready);
        if (recorded.IsFailure)
        {
            return recorded.Error;
        }

        var saved = await ProductionOrderRules.SaveAsync(db, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return await ProductionOrderRecords.DetailsAsync(db, order, clock.Today, cancellationToken);
    }
}
