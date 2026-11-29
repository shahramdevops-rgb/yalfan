namespace Yalfan.Application.Production;

/// <summary>
/// Hands out production order numbers (1, 2, …) from a database sequence, as model numbers are
/// (ADR 0016): two orders opened at the same moment never get the same number. A number taken by
/// a save that then fails is skipped, which is harmless for a label written on paper (ADR 0034).
/// </summary>
public interface IProductionOrderNumbers
{
    Task<int> NextAsync(CancellationToken cancellationToken);
}
