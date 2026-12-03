using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.CancelWorkOrder;

/// <summary>
/// A mistaken work order cancelled («باطل», ADR 0036) while none of its pieces has come back: every
/// piece still with the contractor is taken back, unpaid, with the reason, and the work order stays
/// visible as cancelled. Sent with the revision the page was showing.
/// </summary>
public sealed record CancelWorkOrderCommand(Guid WorkOrderId, int? Revision, string? Reason);

public sealed class CancelWorkOrderValidator : AbstractValidator<CancelWorkOrderCommand>
{
    public CancelWorkOrderValidator()
    {
        RuleFor(command => command.Revision).Revision();
        RuleFor(command => command.Reason).NotEmpty().MaximumLength(WorkOrderDelivery.ReasonMaxLength);
    }
}

/// <summary>
/// Any staff role cancels, as any staff role issues (decided on the plan of 2.3b): nothing of the
/// work order came back, so no money moves, and whoever issued a mistaken one puts it right at
/// once; the audit records who. A closed order does not refuse it, because it gives nothing out.
/// </summary>
internal sealed class CancelWorkOrderHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<CancelWorkOrderCommand, WorkOrderDetails>
{
    public async Task<Result<WorkOrderDetails>> Handle(CancelWorkOrderCommand command, CancellationToken cancellationToken)
    {
        var workOrder = await WorkOrderRecords.LoadAsync(db, command.WorkOrderId, cancellationToken);
        if (workOrder is null)
        {
            return ProductionErrors.WorkOrderNotFound;
        }

        var cancelled = workOrder.Cancel(command.Revision!.Value, command.Reason, clock.UtcNow);
        if (cancelled.IsFailure)
        {
            return cancelled.Error;
        }

        // The raised revision is in the same save: a delivery or a move since the work order was
        // loaded makes this one change nothing, and it says so.
        var saved = await WorkOrderRecords.SaveAsync(db, workOrder.Id, command.Revision!.Value, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return await WorkOrderRecords.DetailsAsync(db, workOrder, clock.Today, cancellationToken);
    }
}
