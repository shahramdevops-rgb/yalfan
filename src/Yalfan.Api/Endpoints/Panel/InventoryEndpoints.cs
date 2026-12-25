using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Application.Inventory;
using Yalfan.Application.Inventory.CreateMaterial;
using Yalfan.Application.Inventory.GetMaterial;
using Yalfan.Application.Inventory.SearchMaterials;
using Yalfan.Application.Inventory.SetMaterialActive;
using Yalfan.Application.Inventory.UpdateMaterial;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// The materials the workshop buys and uses up (task 6.1, ADR 0004). Every staff role may use them, like the other
/// lists, because the operator enters them.
/// </summary>
public sealed class InventoryEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var inventory = endpoints.MapGroup("/panel/inventory").WithTags("Inventory").RequireAuthorization(Policies.Staff);

        MapMaterials(inventory.MapGroup("/materials"));
    }

    private static void MapMaterials(RouteGroupBuilder materials)
    {
        materials.MapGet("/", async Task<Results<Ok<PagedList<MaterialDetails>>, ProblemHttpResult>> (
                string? search,
                bool? isActive,
                int? page,
                int? pageSize,
                IQueryHandler<SearchMaterialsQuery, PagedList<MaterialDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SearchMaterialsQuery(search, isActive, page, pageSize), cancellationToken)).ToOk());

        materials.MapPost("/", async Task<Results<Ok<MaterialDetails>, ProblemHttpResult>> (
                CreateMaterialCommand command,
                ICommandHandler<CreateMaterialCommand, MaterialDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        materials.MapGet("/{id:guid}", async Task<Results<Ok<MaterialDetails>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetMaterialQuery, MaterialDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetMaterialQuery(id), cancellationToken)).ToOk());

        materials.MapPut("/{id:guid}", async Task<Results<Ok<MaterialDetails>, ProblemHttpResult>> (
                Guid id,
                UpdateMaterialRequest request,
                ICommandHandler<UpdateMaterialCommand, MaterialDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new UpdateMaterialCommand(id, request.Name, request.Unit, request.LowLevel),
                    cancellationToken)).ToOk());

        // Not a delete: an inactive one is left out of the pickers for new work (ADR 0022).
        materials.MapPost("/{id:guid}/deactivate", async Task<Results<Ok<MaterialDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetMaterialActiveCommand, MaterialDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetMaterialActiveCommand(id, IsActive: false), cancellationToken)).ToOk());

        materials.MapPost("/{id:guid}/activate", async Task<Results<Ok<MaterialDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetMaterialActiveCommand, MaterialDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetMaterialActiveCommand(id, IsActive: true), cancellationToken)).ToOk());
    }
}

/// <summary>A material's page, saved whole.</summary>
public sealed record UpdateMaterialRequest(string? Name, string? Unit, decimal? LowLevel);
