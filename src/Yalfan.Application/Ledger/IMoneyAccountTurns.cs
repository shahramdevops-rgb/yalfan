namespace Yalfan.Application.Ledger;

/// <summary>
/// Lets two saves that both write a row in one of the workshop's accounts, from pages that do not show it, go one after
/// the other (task 7.1c, ADR 0093 point 27): two contractors paid out of one account at one moment. Neither page is stale,
/// so neither is refused; the second waits and takes the next number.
/// </summary>
public interface IMoneyAccountTurns
{
    /// <summary>
    /// Waits for the save under way in the account and holds the next ones back until this turn ends. Everything saved
    /// within it is kept by <see cref="IMoneyAccountTurn.CommitAsync"/>, and none of it when the turn ends without that.
    /// </summary>
    Task<IMoneyAccountTurn> TakeAsync(Guid accountId, CancellationToken cancellationToken);
}

public interface IMoneyAccountTurn : IAsyncDisposable
{
    /// <summary>The number of the row this turn writes, which no other save can take meanwhile.</summary>
    int NextNumber { get; }

    Task CommitAsync(CancellationToken cancellationToken);
}
