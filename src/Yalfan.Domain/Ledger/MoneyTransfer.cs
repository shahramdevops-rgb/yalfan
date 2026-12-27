using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

/// <summary>
/// The two rows of money moved between two of the workshop's accounts, or of such a move taken back (task 7.1, ADR 0093).
/// They add up to nothing, and are saved together or not at all.
/// </summary>
public sealed record MoneyTransfer(MoneyMovement Side, MoneyMovement OtherSide)
{
    /// <summary>
    /// Takes both sides back with one <paramref name="reason"/>. Taken back in one account alone, the money would be in
    /// both or in neither.
    /// </summary>
    public Result<MoneyTransfer> TakeBack(string? reason, int number, int otherNumber, DateTimeOffset recordedAt)
    {
        if (Side.TransferId is null || Side.TransferId != OtherSide.TransferId || Side.Id == OtherSide.Id)
        {
            throw new InvalidOperationException("The two rows are not the two sides of one transfer.");
        }

        var transferId = Guid.CreateVersion7();
        var side = Side.Reverse(reason, number, recordedAt, transferId);
        if (side.IsFailure)
        {
            return side.Error;
        }

        var otherSide = OtherSide.Reverse(reason, otherNumber, recordedAt, transferId);

        return otherSide.IsFailure ? otherSide.Error : new MoneyTransfer(side.Value, otherSide.Value);
    }
}
