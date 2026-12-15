using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.SetProductInStore;

/// <summary>
/// Shows a model in the store, or takes it out (task 11.1, ADR 0060). Every staff role may, as
/// for the rest of the catalog, because the workshop puts the store's models in itself (roadmap
/// Phase 11). The store shows it only while it is also active; its page comes in 11.5.
/// </summary>
public sealed record SetProductInStoreCommand(Guid Id, bool IsInStore);

internal sealed class SetProductInStoreHandler(IAppDbContext db) : ICommandHandler<SetProductInStoreCommand, ProductDetails>
{
    public async Task<Result<ProductDetails>> Handle(SetProductInStoreCommand command, CancellationToken cancellationToken)
    {
        var product = await ProductRecords.LoadAsync(db, command.Id, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        product.SetInStore(command.IsInStore);

        await db.SaveChangesAsync(cancellationToken);

        return await ProductRecords.DetailsAsync(db, product, cancellationToken);
    }
}
