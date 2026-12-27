using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.GetMoneyAccount;

/// <summary>One of the workshop's own accounts with what is in it (task 7.1, ADR 0093); its rows are read a page at a time.</summary>
public sealed record GetMoneyAccountQuery(Guid Id);

internal sealed class GetMoneyAccountHandler(IAppDbContext db) : IQueryHandler<GetMoneyAccountQuery, MoneyAccountDetails>
{
    public async Task<Result<MoneyAccountDetails>> Handle(GetMoneyAccountQuery query, CancellationToken cancellationToken) =>
        await MoneyAccountRecords.DetailsAsync(db, query.Id, cancellationToken) is { } account ? account : MoneyAccountErrors.NotFound;
}
