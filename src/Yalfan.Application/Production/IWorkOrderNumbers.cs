namespace Yalfan.Application.Production;

/// <summary>
/// Hands out work order numbers (1, 2, …) from a database sequence, as production order numbers
/// are (ADR 0034): two work orders issued at the same moment never get the same number. A number
/// taken by an issue that is then refused or fails is skipped, which is harmless for a label
/// written on the slip (ADR 0003).
/// </summary>
public interface IWorkOrderNumbers
{
    Task<int> NextAsync(CancellationToken cancellationToken);
}
