namespace Yalfan.Application.Catalog;

/// <summary>
/// Hands out the numbers of the groups and of the prints in the store's addresses (1, 2, …; ADR 0090), each from a
/// database sequence of its own, so two people saving at the same moment never get the same number. A number taken by
/// a save that then fails is skipped, which is harmless, as for a model's (<see cref="IProductNumbers"/>).
/// </summary>
public interface IStoreNumbers
{
    Task<int> NextCategoryAsync(CancellationToken cancellationToken);

    Task<int> NextPrintAsync(CancellationToken cancellationToken);
}
