using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.ListPaymentAccounts;

/// <summary>
/// The workshop's bank accounts a contractor's advance or payment can be said to have left (task 7.1c, ADR 0093), for
/// every staff role: their names alone, never what is in them.
/// </summary>
public sealed record ListPaymentAccountsQuery;

/// <summary>
/// <see cref="Accounts"/> are those in use, in the order they were added; the cash is not one, since nobody is paid from it
/// (1405/09/06). <see cref="LastPaidFrom"/> is the one of them the last payment left, for the form to start with, or null.
/// </summary>
public sealed record PaymentAccounts(IReadOnlyList<PaymentAccount> Accounts, Guid? LastPaidFrom);

internal sealed class ListPaymentAccountsHandler(IAppDbContext db) : IQueryHandler<ListPaymentAccountsQuery, PaymentAccounts>
{
    public async Task<Result<PaymentAccounts>> Handle(ListPaymentAccountsQuery query, CancellationToken cancellationToken)
    {
        var accounts = await db.MoneyAccounts.AsNoTracking()
            .Where(account => account.Kind == MoneyAccountKind.Bank && account.IsActive)
            .OrderBy(account => account.Id)
            .Select(account => new PaymentAccount(account.Id, account.Name))
            .ToListAsync(cancellationToken);

        // The last one that stands: one taken back may have been taken back for its account.
        var last = await db.LedgerEntries.AsNoTracking()
            .Where(entry => entry.BankTransferId != null && !db.LedgerEntries.Any(other => other.ReversesId == entry.Id))
            .OrderByDescending(entry => entry.RecordedAt)
            .ThenByDescending(entry => entry.Id)
            .Select(entry => db.BankTransfers.Where(transfer => transfer.Id == entry.BankTransferId).Select(transfer => transfer.MoneyAccountId).Single())
            .FirstOrDefaultAsync(cancellationToken);

        return new PaymentAccounts(accounts, accounts.Any(account => account.Id == last) ? last : null);
    }
}
