using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Reports.GetContractorQuality;

/// <summary>Reject and rework rate (task 2.11, ADR 0043): each contractor's checks over all time.</summary>
public sealed record GetContractorQualityQuery;

/// <summary>
/// One contractor's checks over all time (ADR 0043 points 2 and 3): the good, rework and rejected
/// pieces of every check no reversal takes back (ADR 0035), settled work orders as typed (ADR
/// 0040), pieces taken back not at all (ADR 0036). <see cref="Finished"/> is the pieces he
/// finished, good and rejected, each piece once: the base both shares are taken of, so a piece sent
/// back and brought back right is not counted twice. <see cref="Rework"/> is how many times a
/// piece was sent back, so its share can pass a hundred. Counted as long: a check may hold many
/// millions of pieces, and their sum over all time must not overflow.
/// </summary>
public sealed record ContractorQuality(ReportContractor Contractor, long Accepted, long Rework, long Rejected, long Finished);

/// <summary>
/// Added up in the database, because the checks grow with every day and are all read: a standing
/// check is a row that is neither a reversal nor a take-back and that no reversal names, the
/// Domain's own rule (<c>WorkOrder.StandingChecks</c>); a test holds the two together. Only
/// contractors with a standing check are listed: the worst first, by the share of bad pieces,
/// rework and rejected together, of those finished; one with nothing finished yet has no share and
/// comes last; equal shares in Persian alphabetical order.
/// </summary>
internal sealed class GetContractorQualityHandler(IAppDbContext db) : IQueryHandler<GetContractorQualityQuery, IReadOnlyList<ContractorQuality>>
{
    public async Task<Result<IReadOnlyList<ContractorQuality>>> Handle(GetContractorQualityQuery query, CancellationToken cancellationToken)
    {
        var counts = await db.WorkOrders
            .SelectMany(workOrder => workOrder.Deliveries
                .Where(row => row.ReversesId == null
                    && row.TakenBack == 0
                    && !workOrder.Deliveries.Any(reversal => reversal.ReversesId == row.Id))
                .Select(row => new { workOrder.ContractorId, row.Accepted, row.Rework, row.Rejected }))
            .GroupBy(check => check.ContractorId)
            .Select(checks => new
            {
                ContractorId = checks.Key,
                Accepted = checks.Sum(check => (long)check.Accepted),
                Rework = checks.Sum(check => (long)check.Rework),
                Rejected = checks.Sum(check => (long)check.Rejected),
            })
            .ToDictionaryAsync(contractor => contractor.ContractorId, cancellationToken);

        var contractorIds = counts.Keys.ToList();
        var contractors = await db.Contractors.AsNoTracking()
            .Where(contractor => contractorIds.Contains(contractor.Id))
            .OrderBy(contractor => contractor.FullName)
            .ThenBy(contractor => contractor.Id)
            .Select(contractor => new ReportContractor(contractor.Id, contractor.FullName, contractor.IsActive))
            .ToListAsync(cancellationToken);

        // LINQ's ordering is stable, so contractors of an equal share keep the database's
        // alphabetical order. The share is a decimal: exact enough to order any two real counts.
        return contractors
            .Select(contractor =>
            {
                var count = counts[contractor.Id];
                return new ContractorQuality(contractor, count.Accepted, count.Rework, count.Rejected, count.Accepted + count.Rejected);
            })
            .OrderBy(quality => quality.Finished == 0)
            .ThenByDescending(quality => quality.Finished == 0 ? 0m : (decimal)(quality.Rework + quality.Rejected) / quality.Finished)
            .ToList();
    }
}
