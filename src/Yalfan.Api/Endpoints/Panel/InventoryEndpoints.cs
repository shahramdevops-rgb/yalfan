using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Application.Inventory;
using Yalfan.Application.Inventory.CreateMaterial;
using Yalfan.Application.Inventory.GetLowMaterials;
using Yalfan.Application.Inventory.GetMaterial;
using Yalfan.Application.Inventory.GetMaterialStock;
using Yalfan.Application.Inventory.RecordCount;
using Yalfan.Application.Inventory.RecordPurchase;
using Yalfan.Application.Inventory.ReverseMovement;
using Yalfan.Application.Inventory.SearchMaterials;
using Yalfan.Application.Inventory.SetMaterialActive;
using Yalfan.Application.Inventory.UpdateMaterial;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// The materials the workshop buys and uses up, and what there is of each (tasks 6.1 and 6.2, ADR 0004). Every staff
/// role may use them, like the other lists, because the operator enters them; taking a purchase or a count back too,
/// since no money moves by it (the developer, 1405/10/05). The audit records who.
/// </summary>
public sealed class InventoryEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var inventory = endpoints.MapGroup("/panel/inventory").WithTags("Inventory").RequireAuthorization(Policies.Staff);

        MapMaterials(inventory.MapGroup("/materials"));
        MapStock(inventory.MapGroup("/materials/{id:guid}"));

        // What is running out, for the page the panel opens at.
        inventory.MapGet("/low", async Task<Results<Ok<IReadOnlyList<MaterialInStock>>, ProblemHttpResult>> (
                IQueryHandler<GetLowMaterialsQuery, IReadOnlyList<MaterialInStock>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetLowMaterialsQuery(), cancellationToken)).ToOk());
    }

    private static void MapMaterials(RouteGroupBuilder materials)
    {
        materials.MapGet("/", async Task<Results<Ok<PagedList<MaterialInStock>>, ProblemHttpResult>> (
                string? search,
                bool? isActive,
                int? page,
                int? pageSize,
                IQueryHandler<SearchMaterialsQuery, PagedList<MaterialInStock>> handler,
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

    /// <summary>
    /// A material's stock: what was bought and what was counted. Each write carries the stock's revision the page was
    /// showing and answers the whole stock with its new one, as a contractor's account does (ADR 0039).
    /// </summary>
    private static void MapStock(RouteGroupBuilder material)
    {
        material.MapGet("/stock", async Task<Results<Ok<MaterialStockDetails>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetMaterialStockQuery, MaterialStockDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetMaterialStockQuery(id), cancellationToken)).ToOk());

        material.MapPost("/purchases", async Task<Results<Ok<MaterialStockDetails>, ProblemHttpResult>> (
                Guid id,
                PurchaseRequest request,
                ICommandHandler<RecordPurchaseCommand, MaterialStockDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new RecordPurchaseCommand(
                        id, request.Revision, request.Unit, request.Amount, request.ReceivedOn, request.OnShelfAtCount),
                    cancellationToken)).ToOk());

        material.MapPost("/counts", async Task<Results<Ok<MaterialStockDetails>, ProblemHttpResult>> (
                Guid id,
                CountRequest request,
                ICommandHandler<RecordCountCommand, MaterialStockDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new RecordCountCommand(id, request.Revision, request.Unit, request.Amount), cancellationToken)).ToOk());

        material.MapPost("/movements/{movementId:guid}/reversal", async Task<Results<Ok<MaterialStockDetails>, ProblemHttpResult>> (
                Guid id,
                Guid movementId,
                MovementReversalRequest request,
                ICommandHandler<ReverseMovementCommand, MaterialStockDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new ReverseMovementCommand(id, movementId, request.Revision, request.Reason), cancellationToken)).ToOk());
    }
}

/// <summary>
/// So much came in on a day, in the unit it was typed in, with the stock's revision the page was showing;
/// <paramref name="OnShelfAtCount"/> is asked of the last count's own day alone (ADR 0004 point 17).
/// </summary>
public sealed record PurchaseRequest(int? Revision, string? Unit, decimal? Amount, DateOnly? ReceivedOn, bool? OnShelfAtCount);

/// <summary>So much is on the shelf now, all of it, in the unit it was typed in, with the stock's revision.</summary>
public sealed record CountRequest(int? Revision, string? Unit, decimal? Amount);

/// <summary>Why a purchase or a count is taken back, with the stock's revision.</summary>
public sealed record MovementReversalRequest(int? Revision, string? Reason);

/// <summary>A material's page, saved whole.</summary>
public sealed record UpdateMaterialRequest(string? Name, string? Unit, decimal? LowLevel);
