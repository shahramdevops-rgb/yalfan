using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.IssueWorkOrder;

/// <summary>
/// Gives one outside part of a production order to a contractor (ADR 0003): how many pieces, the
/// day they are due back (the panel types days and sends the day), and the rate the manager chose
/// when the contractor was chosen: the model's (<see cref="RateKind.Model"/>, with the amount the
/// page showed) or another one for this work order only (<see cref="RateKind.Other"/>), in Rial.
/// The work order is issued today, at the rate copied today.
/// </summary>
public sealed record IssueWorkOrderCommand(
    Guid? ProductionOrderId,
    Guid? PartId,
    Guid? ContractorId,
    int? Quantity,
    DateOnly? DueOn,
    RateKind? RateKind,
    long? Rate);

public sealed class IssueWorkOrderValidator : AbstractValidator<IssueWorkOrderCommand>
{
    public IssueWorkOrderValidator()
    {
        RuleFor(command => command.ProductionOrderId).NotEmpty();
        RuleFor(command => command.PartId).NotEmpty();
        RuleFor(command => command.ContractorId).NotEmpty();
        RuleFor(command => command.Quantity).NotNull().GreaterThan(0);
        RuleFor(command => command.DueOn).NotNull();
        RuleFor(command => command.RateKind).NotNull().IsInEnum();
        RuleFor(command => command.Rate).NotNull().GreaterThan(0);
    }
}

/// <summary>
/// Any staff role may issue, at the model's rate or another one, because every staff role may
/// already change the rate card itself (ADR 0021); the audit records who issued it (decided on
/// the plan of 2.2). A deactivated model or a switched-off kind of work does not refuse: the order
/// is open and its pieces are cut, and switching them off stops new work, not work under way.
/// </summary>
internal sealed class IssueWorkOrderHandler(IAppDbContext db, IWorkOrderNumbers numbers, IClock clock)
    : ICommandHandler<IssueWorkOrderCommand, WorkOrderDetails>
{
    public async Task<Result<WorkOrderDetails>> Handle(IssueWorkOrderCommand command, CancellationToken cancellationToken)
    {
        var today = clock.Today;

        // Tracked: issuing raises the order's revision, which keeps two issues at the same moment
        // from both passing the count of pieces left (ADR 0003).
        var order = await ProductionOrderRecords.LoadAsync(db, command.ProductionOrderId!.Value, cancellationToken);
        if (order is null)
        {
            return ProductionErrors.OrderNotFound;
        }

        // Another model's part is not found, as everywhere a part is reached (ADR 0033).
        var partId = command.PartId!.Value;
        var part = await db.ProductParts.AsNoTracking().SingleOrDefaultAsync(p => p.Id == partId, cancellationToken);
        if (part is null || part.ProductId != order.ProductId)
        {
            return ProductionErrors.PartNotFound;
        }

        var contractor = await WorkOrderRecords.ContractorAsync(db, command.ContractorId!.Value, cancellationToken);
        if (contractor is null)
        {
            return ProductionErrors.ContractorNotFound;
        }

        if (!contractor.Contractor.IsActive)
        {
            return ProductionErrors.ContractorInactive;
        }

        // Only an outside part has a kind of work; an inside one is refused by the Domain below.
        if (part.StageId is { } stageId && !contractor.StageIds.Contains(stageId))
        {
            return ProductionErrors.ContractorStageMissing;
        }

        var issued = await WorkOrderRecords.IssuedAsync(db, order.Id, part.Id, cancellationToken);
        var modelRate = await WorkOrderRecords.ModelRateAsync(db, part.Id, today, cancellationToken);

        // Taken after every check that reads the database, so a refused issue rarely uses up a
        // number (as for production orders, ADR 0034).
        var number = await numbers.NextAsync(cancellationToken);

        var rate = new AgreedRate(command.RateKind!.Value, Money.Rial(command.Rate!.Value));
        var workOrder = order.IssueWork(
            number,
            part,
            issued,
            modelRate,
            contractor.Contractor.Id,
            command.Quantity!.Value,
            rate,
            command.DueOn!.Value,
            today,
            clock.UtcNow);
        if (workOrder.IsFailure)
        {
            return workOrder.Error;
        }

        db.WorkOrders.Add(workOrder.Value);

        // The order's raised revision is in the same save: another issue or change of the order
        // since it was loaded makes this one change nothing, and it says so.
        var saved = await ProductionOrderRules.SaveAsync(db, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return await WorkOrderRecords.DetailsAsync(db, workOrder.Value, cancellationToken);
    }
}
