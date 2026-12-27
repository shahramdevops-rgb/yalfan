using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Ledger.ListMoneyAccounts;

/// <summary>
/// Every account of the workshop's own, in use or not, with what is in each (task 7.1, ADR 0093). A handful, so not in
/// pages; the panel sorts them itself, as it does the short lists of the catalog.
/// </summary>
public sealed record ListMoneyAccountsQuery;

internal sealed class ListMoneyAccountsHandler(IAppDbContext db) : IQueryHandler<ListMoneyAccountsQuery, IReadOnlyList<MoneyAccountDetails>>
{
    public async Task<Result<IReadOnlyList<MoneyAccountDetails>>> Handle(ListMoneyAccountsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await MoneyAccountRecords.ReadAsync(db, _ => true, cancellationToken));
}
