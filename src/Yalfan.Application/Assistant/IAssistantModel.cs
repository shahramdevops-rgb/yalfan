namespace Yalfan.Application.Assistant;

/// <summary>
/// The language model behind the assistant, wherever it runs (ADR 0092). Its adapter is in Infrastructure, as the SMS
/// provider's is, because which service can be used from Iran may change, and the store's assistant (11.8) uses the same
/// one. It knows nothing of the panel or the how-to: it is given two texts and gives one back, and never throws for a
/// service that is down.
/// </summary>
public interface IAssistantModel
{
    /// <summary>Whether a service is set up. Without one nothing is asked and the panel shows no way to ask.</summary>
    bool IsOn { get; }

    Task<ModelReply> AskAsync(ModelPrompt prompt, CancellationToken cancellationToken);
}

/// <summary>What the model is told once and for all, and what is asked of it now.</summary>
public sealed record ModelPrompt(string Instructions, string Question);

/// <summary>
/// What came back: the model's text, or why there is none, in a short word (<c>timeout</c>, <c>network</c>,
/// <c>status_503</c>, <see cref="OutOfCredit"/>). The tokens are the service's own count, null when it gave none.
/// </summary>
public sealed record ModelReply(string Model, string? Text, string? Failure, int? InputTokens, int? OutputTokens)
{
    /// <summary>The wallet is empty or the key's ceiling is reached: a person has to pay, so asking again is no use.</summary>
    public const string OutOfCredit = "out_of_credit";
}

/// <summary>How many questions may reach the model in a day, everybody's together (<c>Assistant:QuestionsPerDay</c>).</summary>
public sealed record AssistantLimits(int QuestionsPerDay);
