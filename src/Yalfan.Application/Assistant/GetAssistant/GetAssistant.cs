using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Assistant.GetAssistant;

/// <summary>Whether there is an assistant to ask, so the how-to shows no button that would answer «خاموش است» (ADR 0092).</summary>
public sealed record GetAssistantQuery;

public sealed record AssistantDetails(bool IsOn);

internal sealed class GetAssistantHandler(IAssistantModel model) : IQueryHandler<GetAssistantQuery, AssistantDetails>
{
    public Task<Result<AssistantDetails>> Handle(GetAssistantQuery query, CancellationToken cancellationToken) =>
        Task.FromResult<Result<AssistantDetails>>(new AssistantDetails(model.IsOn));
}
