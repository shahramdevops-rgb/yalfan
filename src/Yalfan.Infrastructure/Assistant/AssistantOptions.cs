namespace Yalfan.Infrastructure.Assistant;

/// <summary>
/// The service the assistant's model runs at (<c>Assistant</c>; ADR 0092). All of it is a setting, because which
/// service can be used from Iran may change: another one, or another model of the same one, needs no release.
/// </summary>
public sealed class AssistantOptions
{
    public const string SectionName = "Assistant";

    /// <summary>The address the service's paths start at, as it writes it (<c>https://…/v1</c>).</summary>
    public string? Url { get; set; }

    /// <summary>
    /// The service's key, from user-secrets or the server's <c>.env</c>, never the repository. Without one there is no
    /// assistant, which is how the panel runs until a service is chosen.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>The model's name as the service writes it.</summary>
    public string? Model { get; set; }

    /// <summary>
    /// How long a model that thinks before it answers may think (<c>low</c>), for a service that takes it; empty sends
    /// nothing. Thinking is paid for as an answer is, and choosing a piece of the how-to needs little.
    /// </summary>
    public string? ReasoningEffort { get; set; }

    /// <summary>
    /// The most tokens an answer may take, its thinking with it. An answer is about a hundred; the rest is room to
    /// think, and an end to a model that goes on without stopping.
    /// </summary>
    public int MaxTokens { get; set; } = 2000;

    /// <summary>
    /// The most questions a day, everybody's together. The month's ceiling in money is set on the key itself, at the
    /// service, which is the one that counts it.
    /// </summary>
    public int QuestionsPerDay { get; set; } = 100;

    /// <summary>
    /// What is missing for the assistant to be on, or null when nothing is. It never stops the API: a panel that does
    /// not start because of a setting of its assistant is worse than one without an assistant. The log says it at start.
    /// </summary>
    internal string? Missing()
    {
        if (string.IsNullOrWhiteSpace(ApiKey))
        {
            return "Assistant:ApiKey is not set";
        }

        // The key and the question travel there, so nothing but https, or this machine itself for a stand-in.
        if (!Uri.TryCreate(Url, UriKind.Absolute, out var url)
            || !(url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.IsLoopback)))
        {
            return "Assistant:Url is not an https address";
        }

        if (string.IsNullOrWhiteSpace(Model))
        {
            return "Assistant:Model is not set";
        }

        if (ApiKey.Any(c => c is <= ' ' or > '~'))
        {
            return "Assistant:ApiKey has a character no key has";
        }

        return QuestionsPerDay > 0 && MaxTokens > 0
            ? null
            : "Assistant:QuestionsPerDay and Assistant:MaxTokens must be greater than zero";
    }
}
