using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Production;
using Yalfan.Application.Production.GetOwnWorkOrder;
using Yalfan.Application.Production.GetOwnWorkOrders;

namespace Yalfan.Api.Endpoints.App;

/// <summary>
/// A contractor's own work orders in his app (ADR 0047), read only. No route names a contractor:
/// each query finds him from the token's user and checks him active, so no request can be pointed
/// at another contractor's rows; another's work order answers as one that does not exist.
/// </summary>
public sealed class AppWorkEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var workOrders = endpoints.MapGroup("/app/work-orders").WithTags("Work").RequireAuthorization(Policies.Contractor);

        workOrders.MapGet("/", async Task<Results<Ok<OwnWork>, ProblemHttpResult>> (
                IQueryHandler<GetOwnWorkOrdersQuery, OwnWork> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetOwnWorkOrdersQuery(), cancellationToken)).ToOk());

        workOrders.MapGet("/{id:guid}", async Task<Results<Ok<OwnWorkOrderDetails>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetOwnWorkOrderQuery, OwnWorkOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetOwnWorkOrderQuery(id), cancellationToken)).ToOk());
    }
}
