using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.GetStorePage;

/// <summary>The store's first page as the panel shows it: its places and the photo in each (ADR 0087).</summary>
public sealed record GetStorePageQuery;

internal sealed class GetStorePageHandler(IAppDbContext db) : IQueryHandler<GetStorePageQuery, StorePageDetails>
{
    public async Task<Result<StorePageDetails>> Handle(GetStorePageQuery query, CancellationToken cancellationToken) =>
        await StorePagePlaces.ReadAsync(db, cancellationToken);
}
