using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Notifications;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.MoveWork;

/// <summary>
/// Moves pieces still with a contractor to another one (ADR 0036), from the work order's page:
/// how many, to whom, the day they are due back (the panel types days and sends the day), and the
/// rate asked again for the new contractor, as when issuing: the model's (with the amount the page
/// showed) or another one for the new work order only, in Rial. Sent with the revision of the work
/// order the page was showing.
/// </summary>
public sealed record MoveWorkCommand(
    Guid WorkOrderId,
    int? Revision,
    int? Quantity,
    Guid? ContractorId,
    DateOnly? DueOn,
    RateKind? RateKind,
    long? Rate);

public sealed class MoveWorkValidator : AbstractValidator<MoveWorkCommand>
{
    public MoveWorkValidator()
    {
        RuleFor(command => command.Revision).Revision();
        RuleFor(command => command.Quantity).NotNull().GreaterThan(0);
        RuleFor(command => command.ContractorId).NotEmpty();
        RuleFor(command => command.DueOn).NotNull();
        RuleFor(command => command.RateKind).NotNull().IsInEnum();
        RuleFor(command => command.Rate).NotNull().GreaterThan(0);
    }
}

/// <summary>
/// Any staff role moves work, as any staff role issues it (decided on the plan of 2.3b): a move
/// pays nobody, since the pieces taken back were never paid, and the audit records who. The pieces
/// are taken back from the first work order and the new one issued in one save, so no piece is
/// ever with nobody, and the new work order passes every rule of issuing, the contractor's
/// included. A closed order refuses it, because closing means nothing more is given out from it.
/// </summary>
internal sealed class MoveWorkHandler(IAppDbContext db, IWorkOrderNumbers numbers, ContractorNotices notices, IClock clock)
    : ICommandHandler<MoveWorkCommand, WorkOrderDetails>
{
    public async Task<Result<WorkOrderDetails>> Handle(MoveWorkCommand command, CancellationToken cancellationToken)
    {
        var today = clock.Today;

        var from = await WorkOrderRecords.LoadAsync(db, command.WorkOrderId, cancellationToken);
        if (from is null)
        {
            return ProductionErrors.WorkOrderNotFound;
        }

        // Tracked, both: the move raises the work order's revision and the order's, so a delivery
        // on the one or an issue from the other at the same moment cannot both pass (ADR 0036).
        // Orders and parts are never deleted, so both are found.
        var order = await ProductionOrderRecords.LoadAsync(db, from.ProductionOrderId, cancellationToken)
            ?? throw new InvalidOperationException("A work order's production order is never deleted.");
        var part = await db.ProductParts.AsNoTracking().SingleAsync(p => p.Id == from.PartId, cancellationToken);

        var contractor = await WorkOrderRecords.CheckContractorAsync(db, command.ContractorId!.Value, part, cancellationToken);
        if (contractor.IsFailure)
        {
            return contractor.Error;
        }

        var issued = await WorkOrderRecords.IssuedAsync(db, order.Id, part.Id, cancellationToken);
        var modelRate = await WorkOrderRecords.ModelRateAsync(db, part.Id, today, cancellationToken);

        // Taken after every check that reads the database, as for an issue (ADR 0003 point 4).
        var number = await numbers.NextAsync(cancellationToken);

        var rate = new AgreedRate(command.RateKind!.Value, Money.Rial(command.Rate!.Value));
        var moved = order.MoveWork(
            number,
            from,
            command.Revision!.Value,
            part,
            issued,
            modelRate,
            contractor.Value.Contractor.Id,
            command.Quantity!.Value,
            rate,
            command.DueOn!.Value,
            today,
            clock.UtcNow);
        if (moved.IsFailure)
        {
            return moved.Error;
        }

        db.WorkOrders.Add(moved.Value);

        // To the new contractor it is a new work order with its own count and return day, told as
        // an issue is; the one who hands the pieces back is in the workshop and is told nothing
        // (decided on 10.5's plan).
        await notices.WorkOrderIssuedAsync(moved.Value, cancellationToken);

        // Both raised revisions are in the same save: a change of either since it was loaded makes
        // this one change nothing, and the answer says which.
        var saved = await WorkOrderRecords.SaveAsync(db, from.Id, command.Revision!.Value, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return await WorkOrderRecords.DetailsAsync(db, from, today, cancellationToken);
    }
}
