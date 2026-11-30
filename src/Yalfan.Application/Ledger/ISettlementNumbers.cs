namespace Yalfan.Application.Ledger;

/// <summary>
/// Hands out settlement numbers (1, 2, …) from a database sequence, as work order numbers are (ADR
/// 0003, ADR 0040): two settlements saved at the same moment never get the same number. A number
/// taken by a settlement that is then refused or fails is skipped, which is harmless for a label
/// written on its receipt.
/// </summary>
public interface ISettlementNumbers
{
    Task<int> NextAsync(CancellationToken cancellationToken);
}
