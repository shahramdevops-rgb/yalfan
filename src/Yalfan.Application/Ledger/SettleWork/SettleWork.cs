using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Ledger.SettleWork;

/// <summary>
/// A settlement (task 2.7, ADR 0040): the contractor's finished work orders ticked on his account's
/// page, each with the revision the page was showing, closed under one number. Any set of them,
/// so both «all at once» and «slip by slip» work (as drawn in 2.0).
/// </summary>
public sealed record SettleWorkCommand(Guid ContractorId, IReadOnlyList<SettledWorkOrderRequest>? WorkOrders);

/// <summary>A work order ticked for a settlement, with its revision as the page showed it.</summary>
public sealed record SettledWorkOrderRequest(Guid? Id, int? Revision);

public sealed class SettleWorkValidator : AbstractValidator<SettleWorkCommand>
{
    public SettleWorkValidator()
    {
        RuleFor(command => command.WorkOrders)
            .NotEmpty()
            .Must(workOrders => workOrders is null || workOrders.Count <= Settlement.MaxWorkOrders)
            .Must(workOrders => workOrders is null || EachOnce(workOrders)).WithErrorCode(LedgerErrors.WorkOrderDuplicate.Code)
            .ForEach(workOrder => workOrder
                .NotNull()
                .ChildRules(each =>
                {
                    each.RuleFor(w => w.Id).NotEmpty();
                    each.RuleFor(w => w.Revision).NotNull().GreaterThan(0);
                }));
    }

    // A missing item (null in the list) is refused by name above; FluentValidation skips the child
    // rules of a null item, so it is passed over here rather than read.
    private static bool EachOnce(IReadOnlyList<SettledWorkOrderRequest?> workOrders)
    {
        var ids = workOrders.Where(workOrder => workOrder?.Id is not null).Select(workOrder => workOrder!.Id).ToList();
        return ids.Distinct().Count() == ids.Count;
    }
}

/// <summary>
/// Any staff role settles (decided on the plan of 2.7): a settlement moves no money and closes only
/// work orders with nothing out; the audit records who. It writes nothing to the account, because
/// each check posted its pay when it was saved (task 2.5); the work orders are closed through
/// Production's own rules (<see cref="WorkOrder.Settle"/>, ARCHITECTURE.md 5). Answers the whole
/// account, with the new settlement in it.
/// </summary>
internal sealed class SettleWorkHandler(IAppDbContext db, ISettlementNumbers numbers, IClock clock)
    : ICommandHandler<SettleWorkCommand, ContractorAccount>
{
    public async Task<Result<ContractorAccount>> Handle(SettleWorkCommand command, CancellationToken cancellationToken)
    {
        if (!await db.Contractors.AnyAsync(c => c.Id == command.ContractorId, cancellationToken))
        {
            return LedgerErrors.ContractorNotFound;
        }

        var ticked = command.WorkOrders!.ToDictionary(workOrder => workOrder.Id!.Value, workOrder => workOrder.Revision!.Value);
        var ids = ticked.Keys.ToList();

        // Tracked, with their rows, to be settled and saved. Another contractor's work order is not
        // found here, as one that does not exist: a settlement closes one contractor's work.
        var workOrders = await db.WorkOrders
            .Include(workOrder => workOrder.Deliveries)
            .Where(workOrder => workOrder.ContractorId == command.ContractorId && ids.Contains(workOrder.Id))
            .OrderBy(workOrder => workOrder.Number)
            .ToListAsync(cancellationToken);
        if (workOrders.Count != ids.Count)
        {
            return ProductionErrors.WorkOrderNotFound;
        }

        // Every work order is asked before a number is taken, so a refused settlement rarely uses one up.
        foreach (var workOrder in workOrders)
        {
            var settleable = workOrder.CheckSettle(ticked[workOrder.Id]);
            if (settleable.IsFailure)
            {
                return Stale(settleable.Error);
            }
        }

        var settlement = Settlement.Create(await numbers.NextAsync(cancellationToken), command.ContractorId, clock.UtcNow);
        foreach (var workOrder in workOrders)
        {
            var settled = workOrder.Settle(ticked[workOrder.Id], settlement.Id);
            if (settled.IsFailure)
            {
                return Stale(settled.Error);
            }
        }

        db.Settlements.Add(settlement);

        var saved = await SaveAsync(ticked, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return (await LedgerRecords.AccountAsync(db, command.ContractorId, cancellationToken))!;
    }

    /// <summary>
    /// A work order changed since the page showed it (a correction, or a settlement from another
    /// page) is answered as the account changed, so the account's page loads it again and shows
    /// what changed before anything is settled unseen (Q.13, ADR 0040).
    /// </summary>
    private static Error Stale(Error error) =>
        error == ProductionErrors.WorkOrderChanged ? LedgerErrors.AccountChanged : error;

    /// <summary>
    /// Saves the settlement and its work orders. Another save of one of them since they were loaded
    /// moved its revision in the database, so EF's concurrency token refuses this one, which changes
    /// nothing and says the account changed. Any other failure is answered the same way only when
    /// a revision did move meanwhile, which is the real cause; otherwise it is a bug and is thrown
    /// (as ADR 0038 point 9, without the provider's error codes in this layer).
    /// </summary>
    private async Task<Result> SaveAsync(Dictionary<Guid, int> ticked, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return LedgerErrors.AccountChanged;
        }
        catch (DbUpdateException)
        {
            // The failed save was rolled back; the other one, which this save waited on, is committed.
            var ids = ticked.Keys.ToList();
            var revisions = await db.WorkOrders.AsNoTracking()
                .Where(workOrder => ids.Contains(workOrder.Id))
                .Select(workOrder => new { workOrder.Id, workOrder.Revision })
                .ToListAsync(cancellationToken);
            if (revisions.Any(workOrder => workOrder.Revision != ticked[workOrder.Id]))
            {
                return LedgerErrors.AccountChanged;
            }

            throw;
        }
    }
}
