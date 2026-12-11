using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Ledger;
using Yalfan.Application.Notifications;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.RecordDelivery;

/// <summary>
/// Pieces brought back and checked the moment they arrive (ADR 0035): the three counts for the
/// whole work order, sent with the revision the page was showing. Every count is sent, zero
/// included, because each is said and nothing is assumed good (the owner's choice, 2.0).
/// </summary>
public sealed record RecordDeliveryCommand(Guid WorkOrderId, int? Revision, int? Accepted, int? Rework, int? Rejected);

public sealed class RecordDeliveryValidator : AbstractValidator<RecordDeliveryCommand>
{
    public RecordDeliveryValidator()
    {
        RuleFor(command => command.Revision).Revision();
        RuleFor(command => command.Accepted).Count();
        RuleFor(command => command.Rework).Count();
        RuleFor(command => command.Rejected).Count();
    }
}

/// <summary>
/// Any staff role records a delivery: the work is checked by the manager or the operator,
/// whoever is there when it arrives (decided 1405/09/08); the audit records who. A closed order
/// or a switched-off contractor does not refuse it, because the pieces are sewn and he is owed
/// for them (decided on the plan of 2.3).
/// </summary>
internal sealed class RecordDeliveryHandler(IAppDbContext db, ContractorNotices notices, IClock clock)
    : ICommandHandler<RecordDeliveryCommand, WorkOrderDetails>
{
    public async Task<Result<WorkOrderDetails>> Handle(RecordDeliveryCommand command, CancellationToken cancellationToken)
    {
        var workOrder = await WorkOrderRecords.LoadAsync(db, command.WorkOrderId, cancellationToken);
        if (workOrder is null)
        {
            return ProductionErrors.WorkOrderNotFound;
        }

        var counts = DeliveryRules.Counts(command.Accepted, command.Rework, command.Rejected);
        var recorded = workOrder.RecordDelivery(command.Revision!.Value, counts, clock.UtcNow);
        if (recorded.IsFailure)
        {
            return recorded.Error;
        }

        // Its good pieces are credited to his account in the same save (task 2.5, ADR 0038), so the
        // account never lacks a check's pay, nor holds pay for a check that was not saved.
        PayLines.PostCheck(db, workOrder, recorded.Value);
        await notices.DeliveryCheckedAsync(workOrder, recorded.Value, cancellationToken);

        // The raised revision is in the same save: another delivery or correction since the work
        // order was loaded makes this one change nothing, and it says so.
        var saved = await WorkOrderRecords.SaveAsync(db, workOrder.Id, command.Revision!.Value, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return await WorkOrderRecords.DetailsAsync(db, workOrder, clock.Today, cancellationToken);
    }
}
