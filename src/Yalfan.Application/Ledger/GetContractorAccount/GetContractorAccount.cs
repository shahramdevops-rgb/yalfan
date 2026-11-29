using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.GetContractorAccount;

public sealed record GetContractorAccountQuery(Guid ContractorId);

internal sealed class GetContractorAccountHandler(IAppDbContext db) : IQueryHandler<GetContractorAccountQuery, ContractorAccount>
{
    public async Task<Result<ContractorAccount>> Handle(GetContractorAccountQuery query, CancellationToken cancellationToken)
    {
        var contractor = await db.Contractors.AsNoTracking()
            .Where(c => c.Id == query.ContractorId)
            .Select(c => new AccountContractor(c.Id, c.FullName, c.IsActive))
            .SingleOrDefaultAsync(cancellationToken);
        if (contractor is null)
        {
            return LedgerErrors.ContractorNotFound;
        }

        // Entries saved in one save share their moment; the id keeps their order the same on every read.
        var entries = await db.LedgerEntries.AsNoTracking()
            .Where(entry => entry.ContractorId == query.ContractorId)
            .OrderBy(entry => entry.RecordedAt)
            .ThenBy(entry => entry.Id)
            .ToListAsync(cancellationToken);

        var payLines = await LedgerRecords.PayLinesAsync(db, entries, cancellationToken);

        return new ContractorAccount(contractor, LedgerEntry.Balance(entries).Amount, LedgerRecords.Details(entries, payLines));
    }
}
