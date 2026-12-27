using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>Reads the workshop's own accounts and saves new rows from a page that saw them all (task 7.1, ADR 0093).</summary>
internal static class MoneyAccountRecords
{
    /// <summary>An account with what is in it, or null when there is no such account.</summary>
    public static async Task<MoneyAccountDetails?> DetailsAsync(IAppDbContext db, Guid accountId, CancellationToken cancellationToken) =>
        (await ReadAsync(db, account => account.Id == accountId, cancellationToken)).SingleOrDefault();

    /// <summary>
    /// The accounts asked for, in the order they were added, each with its rows added up by the database: a bank account
    /// gathers thousands of rows a year, and their sum is one number.
    /// </summary>
    public static async Task<IReadOnlyList<MoneyAccountDetails>> ReadAsync(
        IAppDbContext db, Expression<Func<MoneyAccount, bool>> which, CancellationToken cancellationToken)
    {
        var accounts = await db.MoneyAccounts.AsNoTracking().Where(which).OrderBy(account => account.Id).ToListAsync(cancellationToken);
        var ids = accounts.Select(account => account.Id).ToList();

        // A row and the one that takes it back add up to nothing, the opening balance's too.
        var sums = await db.MoneyMovements.AsNoTracking()
            .Where(movement => ids.Contains(movement.AccountId))
            .GroupBy(movement => movement.AccountId)
            .Select(rows => new
            {
                AccountId = rows.Key,
                Balance = rows.Sum(movement => movement.Amount.Amount),
                Opening = rows.Sum(movement => movement.Kind == MoneyMovementKind.Opening ? movement.Amount.Amount : 0),
                Revision = rows.Max(movement => movement.Number),
            })
            .ToDictionaryAsync(row => row.AccountId, cancellationToken);

        return accounts
            .Select(account =>
            {
                var sum = sums.GetValueOrDefault(account.Id);
                return new MoneyAccountDetails(
                    account.Id,
                    account.Name,
                    account.Kind,
                    account.IsActive,
                    account.OpenedOn,
                    sum?.Opening ?? 0,
                    sum?.Balance ?? 0,
                    sum?.Revision ?? 0);
            })
            .ToList();
    }

    /// <summary>
    /// The account a row is written in, when the page that sends it is not stale: no row was written in it since the page
    /// was loaded (Q.13).
    /// </summary>
    public static async Task<Result<MoneyAccount>> CheckPageAsync(
        IAppDbContext db, Guid accountId, int revision, CancellationToken cancellationToken)
    {
        if (await db.MoneyAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken) is not { } account)
        {
            return MoneyAccountErrors.NotFound;
        }

        return await RevisionAsync(db, accountId, cancellationToken) == revision ? account : MoneyAccountErrors.Changed;
    }

    /// <summary>The number of the account's last row, 0 before the first.</summary>
    public static async Task<int> RevisionAsync(IAppDbContext db, Guid accountId, CancellationToken cancellationToken) =>
        await db.MoneyMovements
            .Where(movement => movement.AccountId == accountId)
            .MaxAsync(movement => (int?)movement.Number, cancellationToken) ?? 0;

    /// <summary>
    /// Saves <paramref name="movement"/>, and the other side of a transfer with it, each with the number after the last
    /// one of its account, and answers the account of the first. When another save took one of those numbers at the same
    /// moment the table's trigger refuses this one, which is answered as changed meanwhile; any other failure is a bug and
    /// is thrown. Asking again keeps the database's error codes out of this layer (as ADR 0038 point 9).
    /// </summary>
    public static async Task<Result<MoneyAccountDetails>> SaveAsync(
        IAppDbContext db, MoneyMovement movement, MoneyMovement? otherSide, CancellationToken cancellationToken)
    {
        db.MoneyMovements.Add(movement);
        if (otherSide is not null)
        {
            db.MoneyMovements.Add(otherSide);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The failed save was rolled back; the other one, which this save waited on, is committed.
            if (await MovedOnAsync(db, movement, cancellationToken)
                || (otherSide is not null && await MovedOnAsync(db, otherSide, cancellationToken)))
            {
                return MoneyAccountErrors.Changed;
            }

            throw;
        }

        // The row just written, and not one another save wrote since: the page never saw that one, so what it sends next is
        // to be refused (Q.13).
        return (await DetailsAsync(db, movement.AccountId, cancellationToken))! with { Revision = movement.Number };
    }

    private static async Task<bool> MovedOnAsync(IAppDbContext db, MoneyMovement unsaved, CancellationToken cancellationToken) =>
        await RevisionAsync(db, unsaved.AccountId, cancellationToken) != unsaved.Number - 1;
}

internal static class MoneyAccountNames
{
    /// <summary>
    /// Whether another account has the name, for a coded answer; the unique index stops one that slips past at the same
    /// moment.
    /// </summary>
    public static Task<bool> TakenAsync(IAppDbContext db, string name, Guid? exceptId, CancellationToken cancellationToken) =>
        db.MoneyAccounts.AnyAsync(account => account.Name == name && account.Id != exceptId, cancellationToken);
}
