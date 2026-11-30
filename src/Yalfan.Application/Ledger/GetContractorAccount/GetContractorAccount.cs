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
        var account = await LedgerRecords.AccountAsync(db, query.ContractorId, cancellationToken);

        return account is null ? LedgerErrors.ContractorNotFound : account;
    }
}
