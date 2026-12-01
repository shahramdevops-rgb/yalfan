using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.SetProductionOrderClosed;

/// <summary>
/// Closes an order, or opens it again when it was closed by mistake (ADR 0034), with the
/// <see cref="Revision"/> its page was showing. Any staff role may do both, so a mistake is put
/// right by the person who made it.
/// </summary>
public sealed record SetProductionOrderClosedCommand(Guid Id, int? Revision, bool Closed);

public sealed class SetProductionOrderClosedValidator : AbstractValidator<SetProductionOrderClosedCommand>
{
    public SetProductionOrderClosedValidator()
    {
        RuleFor(command => command.Revision).Revision();
    }
}

internal sealed class SetProductionOrderClosedHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<SetProductionOrderClosedCommand, ProductionOrderDetails>
{
    public async Task<Result<ProductionOrderDetails>> Handle(SetProductionOrderClosedCommand command, CancellationToken cancellationToken)
    {
        var order = await ProductionOrderRecords.LoadAsync(db, command.Id, cancellationToken);
        if (order is null)
        {
            return ProductionErrors.OrderNotFound;
        }

        var revision = command.Revision!.Value;
        var set = command.Closed ? order.Close(revision, clock.UtcNow) : order.Reopen(revision);
        if (set.IsFailure)
        {
            return set.Error;
        }

        var saved = await ProductionOrderRules.SaveAsync(db, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return await ProductionOrderRecords.DetailsAsync(db, order, clock.Today, cancellationToken);
    }
}
