using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Ledger;
using Yalfan.Application.Ledger.GetOwnAccount;

namespace Yalfan.Api.Endpoints.App;

/// <summary>
/// A contractor's own account in his app (ADR 0047), read only: his balance, every entry as his
/// printed statement says it, and his settlements. The route names no contractor: he is the token's.
/// </summary>
public sealed class AppAccountEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/app/account", async Task<Results<Ok<OwnAccount>, ProblemHttpResult>> (
                IQueryHandler<GetOwnAccountQuery, OwnAccount> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetOwnAccountQuery(), cancellationToken)).ToOk())
            .WithTags("Account")
            .RequireAuthorization(Policies.Contractor);
}
