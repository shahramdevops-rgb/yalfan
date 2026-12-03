using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Application.Production;
using Yalfan.Application.Production.AddPart;
using Yalfan.Application.Production.AddPieceRate;
using Yalfan.Application.Production.CancelWorkOrder;
using Yalfan.Application.Production.ChangePartStage;
using Yalfan.Application.Production.ChangeProductionOrder;
using Yalfan.Application.Production.CorrectDelivery;
using Yalfan.Application.Production.CreateStage;
using Yalfan.Application.Production.GetContractorJobs;
using Yalfan.Application.Production.GetIssuing;
using Yalfan.Application.Production.GetOpenWork;
using Yalfan.Application.Production.GetOpenWorkOrders;
using Yalfan.Application.Production.GetPieceRateHistory;
using Yalfan.Application.Production.GetProductionOrder;
using Yalfan.Application.Production.GetRateCard;
using Yalfan.Application.Production.GetWorkOrder;
using Yalfan.Application.Production.IssueWorkOrder;
using Yalfan.Application.Production.ListParts;
using Yalfan.Application.Production.ListStages;
using Yalfan.Application.Production.MoveWork;
using Yalfan.Application.Production.OpenProductionOrder;
using Yalfan.Application.Production.RecordDelivery;
using Yalfan.Application.Production.RecordProductionOrderCounts;
using Yalfan.Application.Production.RenamePart;
using Yalfan.Application.Production.RenameStage;
using Yalfan.Application.Production.ReorderParts;
using Yalfan.Application.Production.ReorderStages;
using Yalfan.Application.Production.SearchProductionOrders;
using Yalfan.Application.Production.SetPartActive;
using Yalfan.Application.Production.SetProductionOrderClosed;
using Yalfan.Application.Production.SetStageActive;
using Yalfan.Domain.Production;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// The shared stage list (ADR 0018), each model's parts (ADR 0033), the rate card (ADR 0021), the
/// production orders (ADR 0034) and the work orders (ADR 0003). Every staff role may use them,
/// like the catalog lists, because the operator enters the master data with the rates (roadmap
/// 1.6) and the orders from the paper, and issues the work. There is no delete: work orders point
/// at stages and parts, which are deactivated instead (ADR 0022), the rate card is append-only, an
/// order is closed, and a work order is never deleted.
/// </summary>
public sealed class ProductionEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var production = endpoints.MapGroup("/panel/production").WithTags("Production").RequireAuthorization(Policies.Staff);

        MapStages(production.MapGroup("/stages"));
        MapParts(production.MapGroup("/products/{productId:guid}/parts"));
        MapRates(production.MapGroup("/rates"));
        MapOrders(production.MapGroup("/orders"));
        MapWorkOrders(production.MapGroup("/work-orders"));
        MapContractors(production.MapGroup("/contractors/{id:guid}"));

        // Who has work, for receiving what he brings back (task 2.9b): no amount, IBAN or account.
        production.MapGet("/open-work", async Task<Results<Ok<IReadOnlyList<ContractorOpenWork>>, ProblemHttpResult>> (
                IQueryHandler<GetOpenWorkQuery, IReadOnlyList<ContractorOpenWork>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetOpenWorkQuery(), cancellationToken)).ToOk());
    }

    private static void MapStages(RouteGroupBuilder stages)
    {
        stages.MapGet("/", async Task<Results<Ok<IReadOnlyList<StageSummary>>, ProblemHttpResult>> (
                IQueryHandler<ListStagesQuery, IReadOnlyList<StageSummary>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListStagesQuery(), cancellationToken)).ToOk());

        stages.MapPost("/", async Task<Results<Ok<StageSummary>, ProblemHttpResult>> (
                CreateStageCommand command,
                ICommandHandler<CreateStageCommand, StageSummary> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        stages.MapPut("/{id:guid}", async Task<Results<Ok<StageSummary>, ProblemHttpResult>> (
                Guid id,
                RenameRequest request,
                ICommandHandler<RenameStageCommand, StageSummary> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RenameStageCommand(id, request.Name), cancellationToken)).ToOk());

        // The whole list in its new order, after the operator dragged a stage (ADR 0022).
        stages.MapPut("/order", async Task<Results<Ok<IReadOnlyList<StageSummary>>, ProblemHttpResult>> (
                ReorderStagesCommand command,
                ICommandHandler<ReorderStagesCommand, IReadOnlyList<StageSummary>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        // Not a delete: an inactive stage is left out of the pickers (ADR 0022); the rates belong to parts (ADR 0033).
        stages.MapPost("/{id:guid}/deactivate", async Task<Results<Ok<StageSummary>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetStageActiveCommand, StageSummary> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetStageActiveCommand(id, IsActive: false), cancellationToken)).ToOk());

        stages.MapPost("/{id:guid}/activate", async Task<Results<Ok<StageSummary>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetStageActiveCommand, StageSummary> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetStageActiveCommand(id, IsActive: true), cancellationToken)).ToOk());
    }

    /// <summary>
    /// A model's parts. Every change answers the model's whole list in its order, so the page
    /// shows it as saved, as the stages' order does.
    /// </summary>
    private static void MapParts(RouteGroupBuilder parts)
    {
        parts.MapGet("/", async Task<Results<Ok<IReadOnlyList<PartSummary>>, ProblemHttpResult>> (
                Guid productId,
                IQueryHandler<ListPartsQuery, IReadOnlyList<PartSummary>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListPartsQuery(productId), cancellationToken)).ToOk());

        parts.MapPost("/", async Task<Results<Ok<IReadOnlyList<PartSummary>>, ProblemHttpResult>> (
                Guid productId,
                AddPartRequest request,
                ICommandHandler<AddPartCommand, IReadOnlyList<PartSummary>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new AddPartCommand(productId, request.Name, request.Place, request.StageId), cancellationToken)).ToOk());

        // The whole list in its new order, after the operator dragged a part (as the stages, ADR 0022).
        parts.MapPut("/order", async Task<Results<Ok<IReadOnlyList<PartSummary>>, ProblemHttpResult>> (
                Guid productId,
                ReorderPartsRequest request,
                ICommandHandler<ReorderPartsCommand, IReadOnlyList<PartSummary>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ReorderPartsCommand(productId, request.PartIds), cancellationToken)).ToOk());

        parts.MapPut("/{partId:guid}", async Task<Results<Ok<IReadOnlyList<PartSummary>>, ProblemHttpResult>> (
                Guid productId,
                Guid partId,
                RenameRequest request,
                ICommandHandler<RenamePartCommand, IReadOnlyList<PartSummary>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RenamePartCommand(productId, partId, request.Name), cancellationToken)).ToOk());

        parts.MapPut("/{partId:guid}/stage", async Task<Results<Ok<IReadOnlyList<PartSummary>>, ProblemHttpResult>> (
                Guid productId,
                Guid partId,
                ChangePartStageRequest request,
                ICommandHandler<ChangePartStageCommand, IReadOnlyList<PartSummary>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ChangePartStageCommand(productId, partId, request.StageId), cancellationToken)).ToOk());

        // Not a delete: a switched-off part keeps its place and what points at it (ADR 0022).
        parts.MapPost("/{partId:guid}/deactivate", async Task<Results<Ok<IReadOnlyList<PartSummary>>, ProblemHttpResult>> (
                Guid productId,
                Guid partId,
                ICommandHandler<SetPartActiveCommand, IReadOnlyList<PartSummary>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetPartActiveCommand(productId, partId, IsActive: false), cancellationToken)).ToOk());

        parts.MapPost("/{partId:guid}/activate", async Task<Results<Ok<IReadOnlyList<PartSummary>>, ProblemHttpResult>> (
                Guid productId,
                Guid partId,
                ICommandHandler<SetPartActiveCommand, IReadOnlyList<PartSummary>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetPartActiveCommand(productId, partId, IsActive: true), cancellationToken)).ToOk());
    }

    private static void MapRates(RouteGroupBuilder rates)
    {
        // The rates of one model in force on a day (?on=2026-11-23); without it, the workshop's today.
        rates.MapGet("/", async Task<Results<Ok<RateCardDetails>, ProblemHttpResult>> (
                Guid? productId,
                DateOnly? on,
                IQueryHandler<GetRateCardQuery, RateCardDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetRateCardQuery(productId, on), cancellationToken)).ToOk());

        rates.MapGet("/history", async Task<Results<Ok<IReadOnlyList<PieceRateEntry>>, ProblemHttpResult>> (
                Guid? productId,
                Guid? partId,
                IQueryHandler<GetPieceRateHistoryQuery, IReadOnlyList<PieceRateEntry>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetPieceRateHistoryQuery(productId, partId), cancellationToken)).ToOk());

        rates.MapPost("/", async Task<Results<Ok<PieceRateEntry>, ProblemHttpResult>> (
                AddPieceRateCommand command,
                ICommandHandler<AddPieceRateCommand, PieceRateEntry> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());
    }

    /// <summary>
    /// Production orders (ADR 0034). Every change sends the revision its page was showing and
    /// answers the whole order, so the page shows it as saved, with its new revision. No delete:
    /// an order opened by mistake is closed.
    /// </summary>
    private static void MapOrders(RouteGroupBuilder orders)
    {
        orders.MapGet("/", async Task<Results<Ok<PagedList<ProductionOrderListItem>>, ProblemHttpResult>> (
                string? search,
                int? page,
                int? pageSize,
                IQueryHandler<SearchProductionOrdersQuery, PagedList<ProductionOrderListItem>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SearchProductionOrdersQuery(search, page, pageSize), cancellationToken)).ToOk());

        orders.MapPost("/", async Task<Results<Ok<ProductionOrderDetails>, ProblemHttpResult>> (
                OpenProductionOrderCommand command,
                ICommandHandler<OpenProductionOrderCommand, ProductionOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        orders.MapGet("/{id:guid}", async Task<Results<Ok<ProductionOrderDetails>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetProductionOrderQuery, ProductionOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetProductionOrderQuery(id), cancellationToken)).ToOk());

        orders.MapPut("/{id:guid}", async Task<Results<Ok<ProductionOrderDetails>, ProblemHttpResult>> (
                Guid id,
                ChangeProductionOrderRequest request,
                ICommandHandler<ChangeProductionOrderCommand, ProductionOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ChangeProductionOrderCommand(id, request.Revision, request.Lines, request.DueOn), cancellationToken)).ToOk());

        orders.MapPost("/{id:guid}/close", async Task<Results<Ok<ProductionOrderDetails>, ProblemHttpResult>> (
                Guid id,
                RevisionRequest request,
                ICommandHandler<SetProductionOrderClosedCommand, ProductionOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetProductionOrderClosedCommand(id, request.Revision, Closed: true), cancellationToken)).ToOk());

        orders.MapPost("/{id:guid}/reopen", async Task<Results<Ok<ProductionOrderDetails>, ProblemHttpResult>> (
                Guid id,
                RevisionRequest request,
                ICommandHandler<SetProductionOrderClosedCommand, ProductionOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetProductionOrderClosedCommand(id, request.Revision, Closed: false), cancellationToken)).ToOk());

        // The counts typed from the floor, the pieces cut and the bags ready (ADR 0042), apart from
        // the bags' change: that one sends the whole list of bags, and a page saving its bags would
        // otherwise clear the counts it does not show.
        orders.MapPut("/{id:guid}/counts", async Task<Results<Ok<ProductionOrderDetails>, ProblemHttpResult>> (
                Guid id,
                ProductionOrderCountsRequest request,
                ICommandHandler<RecordProductionOrderCountsCommand, ProductionOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RecordProductionOrderCountsCommand(id, request.Revision, request.Cut, request.Ready), cancellationToken)).ToOk());

        // What issuing one part of the order to a contractor shows: the pieces left, the model's
        // rate today and the rates given before (ADR 0003).
        orders.MapGet("/{id:guid}/issuing", async Task<Results<Ok<IssuingDetails>, ProblemHttpResult>> (
                Guid id,
                Guid? partId,
                Guid? contractorId,
                IQueryHandler<GetIssuingQuery, IssuingDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetIssuingQuery(id, partId, contractorId), cancellationToken)).ToOk());
    }

    /// <summary>
    /// Work orders (ADR 0003): one outside part of a production order given to a contractor, at a
    /// rate copied when it is issued. Nothing it was issued with is ever changed or deleted. What
    /// comes back is recorded as deliveries, and a wrong check is corrected by a reversal, never
    /// edited (ADR 0035). Pieces still with him are moved to another contractor, and a mistaken
    /// work order cancelled, by taking them back (ADR 0036). Each change answers the whole work
    /// order with its new revision.
    /// </summary>
    private static void MapWorkOrders(RouteGroupBuilder workOrders)
    {
        workOrders.MapPost("/{id:guid}/deliveries", async Task<Results<Ok<WorkOrderDetails>, ProblemHttpResult>> (
                Guid id,
                DeliveryRequest request,
                ICommandHandler<RecordDeliveryCommand, WorkOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new RecordDeliveryCommand(id, request.Revision, request.Accepted, request.Rework, request.Rejected),
                    cancellationToken)).ToOk());

        // Only the owner and the manager: a correction moves money in or out of an account
        // (decided on the plan of 2.3).
        workOrders.MapPost("/{id:guid}/deliveries/{deliveryId:guid}/correction", async Task<Results<Ok<WorkOrderDetails>, ProblemHttpResult>> (
                Guid id,
                Guid deliveryId,
                CorrectionRequest request,
                ICommandHandler<CorrectDeliveryCommand, WorkOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new CorrectDeliveryCommand(id, deliveryId, request.Revision, request.Reason, request.Accepted, request.Rework, request.Rejected),
                    cancellationToken)).ToOk())
            .RequireAuthorization(Policies.OwnerOrManager);

        // Every staff role, as issuing: neither moves money (decided on the plan of 2.3b, ADR 0036).
        workOrders.MapPost("/{id:guid}/moves", async Task<Results<Ok<WorkOrderDetails>, ProblemHttpResult>> (
                Guid id,
                MoveRequest request,
                ICommandHandler<MoveWorkCommand, WorkOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new MoveWorkCommand(id, request.Revision, request.Quantity, request.ContractorId, request.DueOn, request.RateKind, request.Rate),
                    cancellationToken)).ToOk());

        workOrders.MapPost("/{id:guid}/cancellation", async Task<Results<Ok<WorkOrderDetails>, ProblemHttpResult>> (
                Guid id,
                CancellationRequest request,
                ICommandHandler<CancelWorkOrderCommand, WorkOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new CancelWorkOrderCommand(id, request.Revision, request.Reason), cancellationToken)).ToOk());

        workOrders.MapPost("/", async Task<Results<Ok<WorkOrderDetails>, ProblemHttpResult>> (
                IssueWorkOrderCommand command,
                ICommandHandler<IssueWorkOrderCommand, WorkOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        workOrders.MapGet("/{id:guid}", async Task<Results<Ok<WorkOrderDetails>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetWorkOrderQuery, WorkOrderDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetWorkOrderQuery(id), cancellationToken)).ToOk());
    }

    /// <summary>
    /// A contractor as Production sees him (task 2.9): the work he can be given and the work still
    /// with him, as the screens of issuing and receiving read them. His record and his account
    /// stay under Parties and the Ledger; nothing here names an IBAN or an amount.
    /// </summary>
    private static void MapContractors(RouteGroupBuilder contractor)
    {
        contractor.MapGet("/jobs", async Task<Results<Ok<ContractorJobs>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetContractorJobsQuery, ContractorJobs> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetContractorJobsQuery(id), cancellationToken)).ToOk());

        contractor.MapGet("/open-work-orders", async Task<Results<Ok<OpenWorkOrders>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetOpenWorkOrdersQuery, OpenWorkOrders> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetOpenWorkOrdersQuery(id), cancellationToken)).ToOk());
    }
}

/// <summary>An open order's bags, their numbers and its due date, with the revision its page was showing.</summary>
public sealed record ChangeProductionOrderRequest(int? Revision, IReadOnlyList<OrderLineRequest>? Lines, DateOnly? DueOn);

/// <summary>
/// The pieces cut and the bags ready, as the page shows them (null for not typed yet; a count left
/// out is cleared), with the order's revision the page was showing (ADR 0042).
/// </summary>
public sealed record ProductionOrderCountsRequest(int? Revision, int? Cut, int? Ready);

/// <summary>The revision of the record the page was showing, for a step that names nothing else (ADR 0034).</summary>
public sealed record RevisionRequest(int? Revision);

/// <summary>Pieces brought back, as the three counts of their check, with the work order's revision the page was showing.</summary>
public sealed record DeliveryRequest(int? Revision, int? Accepted, int? Rework, int? Rejected);

/// <summary>Why a check is taken back, and the right counts (all zero to only take it back), with the work order's revision.</summary>
public sealed record CorrectionRequest(int? Revision, string? Reason, int? Accepted, int? Rework, int? Rejected);

/// <summary>
/// Pieces still with a contractor moved to another one: how many, to whom, the day they are due
/// back, and the rate agreed for him, with the revision of the work order the page was showing.
/// </summary>
public sealed record MoveRequest(int? Revision, int? Quantity, Guid? ContractorId, DateOnly? DueOn, RateKind? RateKind, long? Rate);

/// <summary>Why a mistaken work order is cancelled, with its revision the page was showing.</summary>
public sealed record CancellationRequest(int? Revision, string? Reason);

/// <summary>A new part of a model: its name, outside or inside, and the kind of work of an outside part.</summary>
public sealed record AddPartRequest(string? Name, PartPlace? Place, Guid? StageId);

/// <summary>The body of putting a model's parts in a new order: every part, once.</summary>
public sealed record ReorderPartsRequest(IReadOnlyList<Guid>? PartIds);

/// <summary>The kind of work an outside part is, one of the shared stages.</summary>
public sealed record ChangePartStageRequest(Guid? StageId);
