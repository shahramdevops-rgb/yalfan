using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Ledger;
using Yalfan.Application.Notifications;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.CorrectDelivery;

/// <summary>
/// A wrongly typed check corrected (ADR 0035): it is taken back with its reason, and the right
/// counts, when any is above zero, are entered in the same save. All three zero only takes the
/// check back, for one typed on the wrong work order. Sent with the revision the page was showing.
/// </summary>
public sealed record CorrectDeliveryCommand(
    Guid WorkOrderId,
    Guid DeliveryId,
    int? Revision,
    string? Reason,
    int? Accepted,
    int? Rework,
    int? Rejected);

public sealed class CorrectDeliveryValidator : AbstractValidator<CorrectDeliveryCommand>
{
    public CorrectDeliveryValidator()
    {
        RuleFor(command => command.Revision).Revision();
        RuleFor(command => command.Reason).NotEmpty().MaximumLength(WorkOrderDelivery.ReasonMaxLength);
        RuleFor(command => command.Accepted).Count();
        RuleFor(command => command.Rework).Count();
        RuleFor(command => command.Rejected).Count();
    }
}

/// <summary>
/// Only the manager and the owner correct, because a correction moves money in or out of a
/// contractor's account (decided on the plan of 2.3); the API's policy checks it, and the audit
/// records who. A settled work order refuses it (ADR 0040): its fix is then an entry in the
/// account with its reason.
/// </summary>
internal sealed class CorrectDeliveryHandler(IAppDbContext db, ContractorNotices notices, IClock clock)
    : ICommandHandler<CorrectDeliveryCommand, WorkOrderDetails>
{
    public async Task<Result<WorkOrderDetails>> Handle(CorrectDeliveryCommand command, CancellationToken cancellationToken)
    {
        var workOrder = await WorkOrderRecords.LoadAsync(db, command.WorkOrderId, cancellationToken);
        if (workOrder is null)
        {
            return ProductionErrors.WorkOrderNotFound;
        }

        var counts = DeliveryRules.Counts(command.Accepted, command.Rework, command.Rejected);
        var corrected = workOrder.CorrectDelivery(command.Revision!.Value, command.DeliveryId, command.Reason, counts, clock.UtcNow);
        if (corrected.IsFailure)
        {
            return corrected.Error;
        }

        // In the same save: the wrong check's pay taken back with the same reason, and the right
        // counts' pay credited (task 2.5, ADR 0038). Another correction that took the pay back since
        // the work order was loaded moved its revision too, so this page is stale.
        var posted = await PayLines.PostCorrectionAsync(db, workOrder, corrected.Value, cancellationToken);
        if (posted.IsFailure)
        {
            return posted.Error == LedgerErrors.EntryReversed ? ProductionErrors.WorkOrderChanged : posted.Error;
        }

        // The right counts and their pay, so the message he kept from the check is put right.
        await notices.CheckCorrectedAsync(workOrder, corrected.Value, cancellationToken);

        var saved = await WorkOrderRecords.SaveAsync(db, workOrder.Id, command.Revision!.Value, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return await WorkOrderRecords.DetailsAsync(db, workOrder, clock.Today, cancellationToken);
    }
}
