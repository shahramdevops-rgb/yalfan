using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Reports.GetContractorBalances;

/// <summary>Owed per contractor (task 2.11, ADR 0043): every contractor's account that is not square.</summary>
public sealed record GetContractorBalancesQuery;

/// <summary>
/// The accounts that are not square, and their two sides added up apart, in Rial:
/// <see cref="OwedByWorkshop"/>, the balances in the contractors' favour, and
/// <see cref="OwedToWorkshop"/>, the debts, as a positive figure. Never netted, so an advance
/// larger than the work is not hidden under what the others are owed (ADR 0043 point 4).
/// </summary>
public sealed record ContractorBalances(long OwedByWorkshop, long OwedToWorkshop, IReadOnlyList<ContractorBalance> Contractors);

/// <summary>
/// One account: positive what the workshop owes him, negative what he owes it (ADR 0037), every
/// entry added up, credits included (ADR 0041). The same figure as his account's page.
/// </summary>
public sealed record ContractorBalance(ReportContractor Contractor, long Balance);

/// <summary>
/// Added up in the database: an entry's amount is stored signed by its kind and an account holds
/// Rial only (ADR 0037), so a balance is the sum of its amounts, as
/// <see cref="Domain.Ledger.LedgerEntry.Balance"/> adds them. The most owed first, the largest
/// debt last; equal balances in Persian alphabetical order (the name column's collation).
/// </summary>
internal sealed class GetContractorBalancesHandler(IAppDbContext db) : IQueryHandler<GetContractorBalancesQuery, ContractorBalances>
{
    public async Task<Result<ContractorBalances>> Handle(GetContractorBalancesQuery query, CancellationToken cancellationToken)
    {
        var balances = db.LedgerEntries
            .GroupBy(entry => entry.ContractorId)
            .Select(account => new { ContractorId = account.Key, Balance = account.Sum(entry => entry.Amount.Amount) })
            .Where(account => account.Balance != 0);

        var rows = await db.Contractors.AsNoTracking()
            .Join(
                balances,
                contractor => contractor.Id,
                account => account.ContractorId,
                (contractor, account) => new { contractor.Id, contractor.FullName, contractor.IsActive, account.Balance })
            .OrderByDescending(row => row.Balance)
            .ThenBy(row => row.FullName)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

        return new ContractorBalances(
            rows.Where(row => row.Balance > 0).Sum(row => row.Balance),
            -rows.Where(row => row.Balance < 0).Sum(row => row.Balance),
            rows.Select(row => new ContractorBalance(new ReportContractor(row.Id, row.FullName, row.IsActive), row.Balance)).ToList());
    }
}
