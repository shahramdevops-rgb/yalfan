using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Security;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.GetOwnAccount;

/// <summary>
/// The account of the contractor making the request, for his app (ADR 0047). It names no
/// contractor: he is the token's, found and checked active on every request.
/// </summary>
public sealed record GetOwnAccountQuery;

internal sealed class GetOwnAccountHandler(IAppDbContext db, ICurrentUser currentUser) : IQueryHandler<GetOwnAccountQuery, OwnAccount>
{
    public async Task<Result<OwnAccount>> Handle(GetOwnAccountQuery query, CancellationToken cancellationToken)
    {
        var contractor = await AppContractor.FindAsync(db, currentUser, cancellationToken);
        if (contractor.IsFailure)
        {
            return contractor.Error;
        }

        // The panel's own reading of the account, so the app's figures are the office's.
        var account = await LedgerRecords.AccountAsync(db, contractor.Value, cancellationToken);

        return account is null ? LedgerErrors.ContractorNotFound : OwnAccounts.From(account);
    }
}
