using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Yalfan.Application.Ledger;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Infrastructure.Ledger;

/// <summary>
/// A turn is a transaction that holds the account's row, the same lock the trigger on its rows takes (ADR 0093), and takes
/// it before anything else is written, so two turns never wait for each other.
/// </summary>
internal sealed class MoneyAccountTurns(AppDbContext db) : IMoneyAccountTurns
{
    public async Task<IMoneyAccountTurn> TakeAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await db.Database
                .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM money_accounts WHERE id = {accountId} FOR NO KEY UPDATE")
                .ToListAsync(cancellationToken);

            // A statement of its own: one asked together with the lock would not see the row it waited for.
            var last = await db.MoneyMovements
                .Where(movement => movement.AccountId == accountId)
                .MaxAsync(movement => (int?)movement.Number, cancellationToken) ?? 0;

            return new Turn(transaction, last + 1);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private sealed class Turn(IDbContextTransaction transaction, int nextNumber) : IMoneyAccountTurn
    {
        public int NextNumber => nextNumber;

        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

        // Rolls back what was not committed.
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
