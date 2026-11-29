using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.GetIssuing;

/// <summary>
/// What the issuing page shows once the contractor and the job are chosen (ADR 0003): how many
/// pieces of the part are left on the order, and the rate question with what was given before.
/// </summary>
public sealed record GetIssuingQuery(Guid ProductionOrderId, Guid? PartId, Guid? ContractorId);

/// <summary>
/// <see cref="PiecesLeft"/> of the part on the order; the model's rate in force today, or none
/// (the work order is then refused); and the rates given before for this part, read from the work
/// orders rather than a second rate card (decided 1405/09/08): the last one to this contractor,
/// and the last one to each other contractor, newest first.
/// </summary>
public sealed record IssuingDetails(
    int PiecesLeft,
    RateInForce? ModelRate,
    PastRate? LastToContractor,
    IReadOnlyList<PastRate> LastToOthers);

/// <summary>The model's rate for the part today: the pay for one piece in Rial and the day it started.</summary>
public sealed record RateInForce(long Amount, DateOnly StartsOn);

/// <summary>A rate given before for the part: to whom, on which work order, how much a piece in Rial, and when.</summary>
public sealed record PastRate(WorkOrderContractor Contractor, Guid WorkOrderId, int WorkOrderNumber, long Rate, DateTimeOffset IssuedAt);

public sealed class GetIssuingValidator : AbstractValidator<GetIssuingQuery>
{
    public GetIssuingValidator()
    {
        RuleFor(query => query.PartId).NotEmpty();
        RuleFor(query => query.ContractorId).NotEmpty();
    }
}

internal sealed class GetIssuingHandler(IAppDbContext db, IClock clock) : IQueryHandler<GetIssuingQuery, IssuingDetails>
{
    public async Task<Result<IssuingDetails>> Handle(GetIssuingQuery query, CancellationToken cancellationToken)
    {
        var order = await db.ProductionOrders.AsNoTracking()
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == query.ProductionOrderId, cancellationToken);
        if (order is null)
        {
            return ProductionErrors.OrderNotFound;
        }

        var partId = query.PartId!.Value;
        var part = await db.ProductParts.AsNoTracking().SingleOrDefaultAsync(p => p.Id == partId, cancellationToken);
        if (part is null || part.ProductId != order.ProductId)
        {
            return ProductionErrors.PartNotFound;
        }

        // An inside part gets no work order, so nothing is left of it to give out (ADR 0033).
        if (part.Place != PartPlace.Outside)
        {
            return ProductionErrors.PartInside;
        }

        var contractorId = query.ContractorId!.Value;
        if (!await db.Contractors.AnyAsync(contractor => contractor.Id == contractorId, cancellationToken))
        {
            return ProductionErrors.ContractorNotFound;
        }

        var issued = await WorkOrderRecords.IssuedAsync(db, order.Id, part.Id, cancellationToken);
        var modelRate = await WorkOrderRecords.ModelRateAsync(db, part.Id, clock.Today, cancellationToken);
        var lastToEach = await LastToEachAsync(part.Id, cancellationToken);

        return new IssuingDetails(
            order.PiecesLeft(part, issued),
            modelRate is null ? null : new RateInForce(modelRate.Amount.Amount, modelRate.StartsOn),
            lastToEach.SingleOrDefault(past => past.Contractor.Id == contractorId),
            lastToEach.Where(past => past.Contractor.Id != contractorId).ToList());
    }

    /// <summary>
    /// The last work order of the part to each contractor who was given it, on any order of the
    /// model, newest first. A part is given to a few contractors over the years, so the work
    /// orders of the part are read whole and the last of each is picked here.
    /// </summary>
    private async Task<List<PastRate>> LastToEachAsync(Guid partId, CancellationToken cancellationToken)
    {
        var given = await db.WorkOrders.AsNoTracking()
            .Where(workOrder => workOrder.PartId == partId)
            .Select(workOrder => new { workOrder.Id, workOrder.Number, workOrder.ContractorId, Rate = workOrder.Rate.Amount, workOrder.IssuedAt })
            .ToListAsync(cancellationToken);

        // The number breaks a tie between two issued at the same instant: the later number was issued last.
        var last = given
            .GroupBy(workOrder => workOrder.ContractorId)
            .Select(each => each.OrderByDescending(w => w.IssuedAt).ThenByDescending(w => w.Number).First())
            .OrderByDescending(w => w.IssuedAt)
            .ThenByDescending(w => w.Number)
            .ToList();

        var contractorIds = last.Select(workOrder => workOrder.ContractorId).ToList();
        var contractors = await db.Contractors.AsNoTracking()
            .Where(contractor => contractorIds.Contains(contractor.Id))
            .Select(contractor => new WorkOrderContractor(contractor.Id, contractor.FullName, contractor.IsActive))
            .ToDictionaryAsync(contractor => contractor.Id, cancellationToken);

        return last
            .Select(workOrder => new PastRate(contractors[workOrder.ContractorId], workOrder.Id, workOrder.Number, workOrder.Rate, workOrder.IssuedAt))
            .ToList();
    }
}
