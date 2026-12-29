using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Ledger;
using Yalfan.Application.Ledger.CreateExpenseCategory;
using Yalfan.Application.Ledger.ListExpenseCategories;
using Yalfan.Application.Ledger.RenameExpenseCategory;
using Yalfan.Application.Ledger.SetExpenseCategoryActive;
using Yalfan.Application.Ledger.SetExpenseReminder;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// What money that went out of the workshop's accounts was for (task 7.3, ADR 0096): the list its owner and its manager keep.
/// For the two of them alone, as the accounts are, since nobody else writes a row that names one.
/// </summary>
public sealed class ExpenseCategoryEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var categories = endpoints.MapGroup("/panel/expense-categories")
            .WithTags("ExpenseCategories")
            .RequireAuthorization(Policies.OwnerOrManager);

        categories.MapGet("/", async Task<Results<Ok<IReadOnlyList<ExpenseCategoryDetails>>, ProblemHttpResult>> (
                IQueryHandler<ListExpenseCategoriesQuery, IReadOnlyList<ExpenseCategoryDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListExpenseCategoriesQuery(), cancellationToken)).ToOk());

        categories.MapPost("/", async Task<Results<Ok<ExpenseCategoryDetails>, ProblemHttpResult>> (
                CreateExpenseCategoryCommand command,
                ICommandHandler<CreateExpenseCategoryCommand, ExpenseCategoryDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());

        categories.MapPut("/{id:guid}", async Task<Results<Ok<ExpenseCategoryDetails>, ProblemHttpResult>> (
                Guid id,
                RenameRequest request,
                ICommandHandler<RenameExpenseCategoryCommand, ExpenseCategoryDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RenameExpenseCategoryCommand(id, request.Name), cancellationToken)).ToOk());

        // Apart from the name, so a name put right on an old page does not take the reminder off.
        categories.MapPut("/{id:guid}/reminder", async Task<Results<Ok<ExpenseCategoryDetails>, ProblemHttpResult>> (
                Guid id,
                ExpenseReminderRequest request,
                ICommandHandler<SetExpenseReminderCommand, ExpenseCategoryDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetExpenseReminderCommand(id, request.Day), cancellationToken)).ToOk());

        // Not a delete: an inactive one is left out of the form, and the rows that name it keep it (ADR 0022).
        categories.MapPost("/{id:guid}/deactivate", async Task<Results<Ok<ExpenseCategoryDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetExpenseCategoryActiveCommand, ExpenseCategoryDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetExpenseCategoryActiveCommand(id, IsActive: false), cancellationToken)).ToOk());

        categories.MapPost("/{id:guid}/activate", async Task<Results<Ok<ExpenseCategoryDetails>, ProblemHttpResult>> (
                Guid id,
                ICommandHandler<SetExpenseCategoryActiveCommand, ExpenseCategoryDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SetExpenseCategoryActiveCommand(id, IsActive: true), cancellationToken)).ToOk());
    }
}

/// <summary>The day of each month from which an expense is reminded of; null takes the reminder off (task 7.3c).</summary>
public sealed record ExpenseReminderRequest(int? Day);
