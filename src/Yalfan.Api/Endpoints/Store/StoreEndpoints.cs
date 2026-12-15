using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Application.Catalog.GetStoreBag;
using Yalfan.Application.Catalog.GetStoreCatalog;
using Yalfan.Application.Common.Handlers;

namespace Yalfan.Api.Endpoints.Store;

/// <summary>
/// The store's door (task 11.1, ADR 0060): the catalog as the public sees it, read only, with no
/// login, its language in the address (<c>/store/fa/…</c>, <c>/store/ar/…</c>, <c>/store/en/…</c>).
/// Which models it shows is decided in one place, <c>StoreShelf</c>. Who reaches it from outside
/// is decided with where the store is served from (11.2b): until then the proxy does not forward it.
/// </summary>
public sealed class StoreEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        // How long an answer may be kept is set by the path, in UseStoreCaching (ADR 0060 point 19).
        var store = endpoints.MapGroup("/store/{locale}").WithTags("Store").AllowAnonymous();

        store.MapGet("/catalog", async Task<Results<Ok<StoreCatalog>, ProblemHttpResult>> (
                string locale,
                IQueryHandler<GetStoreCatalogQuery, StoreCatalog> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetStoreCatalogQuery(locale), cancellationToken)).ToOk());

        store.MapGet("/bags/{number:int}", async Task<Results<Ok<StoreBag>, ProblemHttpResult>> (
                string locale,
                int number,
                IQueryHandler<GetStoreBagQuery, StoreBag> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetStoreBagQuery(locale, number), cancellationToken)).ToOk());
    }
}
