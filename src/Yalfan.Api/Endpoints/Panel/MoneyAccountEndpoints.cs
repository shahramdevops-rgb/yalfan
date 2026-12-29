using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Application.Ledger;
using Yalfan.Application.Ledger.CreateMoneyAccount;
using Yalfan.Application.Ledger.GetMoneyAccount;
using Yalfan.Application.Ledger.ListMoneyAccounts;
using Yalfan.Application.Ledger.ListMoneyMovements;
using Yalfan.Application.Ledger.RecordMoneyMovement;
using Yalfan.Application.Ledger.RecordOpeningBalance;
using Yalfan.Application.Ledger.ReverseMoneyMovement;
using Yalfan.Application.Ledger.SetMoneyAccountActive;
using Yalfan.Application.Ledger.TransferMoney;
using Yalfan.Application.Ledger.UpdateMoneyAccount;
using Yalfan.Domain.Ledger;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// The workshop's own bank accounts and its cash (task 7.1, ADR 0093). Only the owner and the manager: every answer here
/// says how much money the workshop has, which the operator does not need for their work (the developer, 1405/10/06). Each
/// row written carries the account's revision the page was showing and answers the account with its new one.
/// </summary>
public sealed class MoneyAccountEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var accounts = endpoints.MapGroup("/panel/money-accounts").WithTags("MoneyAccounts").RequireAuthorization(Policies.OwnerOrManager);

        MapAccounts(accounts);
        MapMovements(accounts.MapGroup("/{id:guid}"));
    }

    private static void MapAccounts(RouteGroupBuilder accounts)
    {
        accounts.MapGet("/", async Task<Results<Ok<IReadOnlyList<MoneyAccountDetails>>, ProblemHttpResult>> (
                IQueryHandler<ListMoneyAccountsQuery, IReadOnlyList<MoneyAccountDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListMoneyAccountsQuery(), cancellationToken)).ToOk());

        accounts.MapPost("/", async Task<Results<Ok<MoneyAccountDetails>, ProblemHttpResult>> (
                CreateMoneyAccountCommand command,
                ICommandHandler<CreateMoneyAccountCommand, MoneyAccountDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        accounts.MapGet("/{id:guid}", async Task<Results<Ok<MoneyAccountDetails>, ProblemHttpResult>> (
                Guid id,
                IQueryHandler<GetMoneyAccountQuery, MoneyAccountDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetMoneyAccountQuery(id), cancellationToken)).ToOk());

        accounts.MapPut("/{id:guid}", async Task<Results<Ok<MoneyAccountDetails>, ProblemHttpResult>> (
                Guid id,
                UpdateMoneyAccountRequest request,
                ICommandHandler<UpdateMoneyAccountCommand, MoneyAccountDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new UpdateMoneyAccountCommand(id, request.Name, request.Kind), cancellationToken)).ToOk());

        // Not a delete: an inactive one is left out of the pickers for new payments (ADR 0022).
        accounts.MapPost("/{id:guid}/deactivate", async Task<Results<Ok<MoneyAccountDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetMoneyAccountActiveCommand, MoneyAccountDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetMoneyAccountActiveCommand(id, IsActive: false), cancellationToken)).ToOk());

        accounts.MapPost("/{id:guid}/activate", async Task<Results<Ok<MoneyAccountDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetMoneyAccountActiveCommand, MoneyAccountDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetMoneyAccountActiveCommand(id, IsActive: true), cancellationToken)).ToOk());
    }

    private static void MapMovements(RouteGroupBuilder account)
    {
        account.MapGet("/movements", async Task<Results<Ok<PagedList<MoneyMovementDetails>>, ProblemHttpResult>> (
                Guid id,
                int? page,
                int? pageSize,
                IQueryHandler<ListMoneyMovementsQuery, PagedList<MoneyMovementDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListMoneyMovementsQuery(id, page, pageSize), cancellationToken)).ToOk());

        account.MapPost("/movements", async Task<Results<Ok<MoneyAccountDetails>, ProblemHttpResult>> (
                Guid id,
                MoneyMovementRequest request,
                ICommandHandler<RecordMoneyMovementCommand, MoneyAccountDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new RecordMoneyMovementCommand(
                        id,
                        request.Revision,
                        request.Kind,
                        request.Amount,
                        request.OccurredOn,
                        request.Reason,
                        request.ExpenseCategoryId),
                    cancellationToken)).ToOk());

        account.MapPost("/opening", async Task<Results<Ok<MoneyAccountDetails>, ProblemHttpResult>> (
                Guid id,
                OpeningBalanceRequest request,
                ICommandHandler<RecordOpeningBalanceCommand, MoneyAccountDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RecordOpeningBalanceCommand(id, request.Revision, request.Amount), cancellationToken)).ToOk());

        account.MapPost("/transfers", async Task<Results<Ok<MoneyAccountDetails>, ProblemHttpResult>> (
                Guid id,
                MoneyTransferRequest request,
                ICommandHandler<TransferMoneyCommand, MoneyAccountDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new TransferMoneyCommand(id, request.Revision, request.ToAccountId, request.Amount, request.OccurredOn),
                    cancellationToken)).ToOk());

        account.MapPost("/movements/{movementId:guid}/reversal", async Task<Results<Ok<MoneyAccountDetails>, ProblemHttpResult>> (
                Guid id,
                Guid movementId,
                MoneyMovementReversalRequest request,
                ICommandHandler<ReverseMoneyMovementCommand, MoneyAccountDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new ReverseMoneyMovementCommand(id, movementId, request.Revision, request.Reason), cancellationToken)).ToOk());
    }
}

/// <summary>An account's name and kind, saved together.</summary>
public sealed record UpdateMoneyAccountRequest(string? Name, MoneyAccountKind? Kind);

/// <summary>
/// Money that came in, with what it was, or went out, with the expense category it was for and more in words if there is
/// more to say; in Rial, on the day it moved, with the account's revision the page was showing.
/// </summary>
public sealed record MoneyMovementRequest(
    int? Revision, MoneyMovementKind? Kind, long? Amount, DateOnly? OccurredOn, string? Reason, Guid? ExpenseCategoryId);

/// <summary>What was in the account on the day it was added, in Rial, with the account's revision.</summary>
public sealed record OpeningBalanceRequest(int? Revision, long? Amount);

/// <summary>Money moved from this account to another of the workshop's own, in Rial, with this account's revision.</summary>
public sealed record MoneyTransferRequest(int? Revision, Guid? ToAccountId, long? Amount, DateOnly? OccurredOn);

/// <summary>Why a row is taken back, with the account's revision.</summary>
public sealed record MoneyMovementReversalRequest(int? Revision, string? Reason);
