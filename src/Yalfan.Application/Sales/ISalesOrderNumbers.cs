namespace Yalfan.Application.Sales;

/// <summary>
/// Hands out the sales orders' numbers (1001, 1002, …) from a database sequence, so two orders left at the same moment never
/// get the same one. A number taken by a save that then fails is skipped, which is harmless, as for a model's
/// (<see cref="Catalog.IProductNumbers"/>).
/// </summary>
public interface ISalesOrderNumbers
{
    Task<int> NextAsync(CancellationToken cancellationToken);
}
