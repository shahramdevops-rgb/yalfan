using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Assistant.AskHowTo;
using Yalfan.Application.Assistant.GetAssistant;
using Yalfan.Application.Common.Handlers;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// The panel's assistant (task 3.11, ADR 0092): whether there is one, and a question to it, answered by pieces of the
/// how-to. Every staff role, as the how-to itself, because it reads nothing of the workshop's records.
/// </summary>
public sealed class AssistantEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var assistant = endpoints.MapGroup("/panel/assistant").WithTags("Assistant").RequireAuthorization(Policies.Staff);

        assistant.MapGet("/", async Task<Results<Ok<AssistantDetails>, ProblemHttpResult>> (
                IQueryHandler<GetAssistantQuery, AssistantDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetAssistantQuery(), cancellationToken)).ToOk());

        assistant.MapPost("/questions", async Task<Results<Ok<HowToAnswer>, ProblemHttpResult>> (
                AskHowToCommand command,
                ICommandHandler<AskHowToCommand, HowToAnswer> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(command, cancellationToken)).ToOk());
    }
}
