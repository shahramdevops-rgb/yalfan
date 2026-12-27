using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Yalfan.Application.Assistant;

namespace Yalfan.Infrastructure.Assistant;

/// <summary>
/// Asks a model through <c>POST chat/completions</c>, the one shape every Iranian service looked at speaks (ADR 0092),
/// so another service is another address, key and model's name. A service that is down, slow or out of money comes back
/// as a reason, never an exception: only the assistant says so, and the panel goes on. Never asked twice for one
/// question, since each try may be paid for and a person can press the button again. Nothing here logs the question, the
/// answer or the key.
/// </summary>
internal sealed partial class OpenAiCompatibleModel(
    HttpClient http,
    IOptionsMonitor<AssistantOptions> options,
    ILogger<OpenAiCompatibleModel> logger) : IAssistantModel
{
    /// <summary>A small model on a busy card takes some seconds; past this the person has gone back to the list.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(40);

    /// <summary>Far more than an answer of a few hundred words.</summary>
    public const int LargestAnswer = 1024 * 1024;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public bool IsOn => options.CurrentValue.Missing() is null;

    public async Task<ModelReply> AskAsync(ModelPrompt prompt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(prompt);

        var settings = options.CurrentValue;
        if (settings.Missing() is { } missing)
        {
            throw new InvalidOperationException($"The assistant is off: {missing}.");
        }

        var model = settings.Model!;
        var body = new Request(
            model,
            [new Message("system", prompt.Instructions), new Message("user", prompt.Question)],
            Temperature: 0,
            settings.MaxTokens,
            new ResponseFormat("json_object"),
            string.IsNullOrWhiteSpace(settings.ReasoningEffort) ? null : settings.ReasoningEffort);

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"{settings.Url!.TrimEnd('/')}/chat/completions"))
        {
            Content = JsonContent.Create(body, options: Json),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            return await ReadAsync(response, model, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            LogUnreachable(logger, model, exception.HttpRequestError);
            return Failed(model, "network");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogTimedOut(logger, model, Timeout.TotalSeconds);
            return Failed(model, "timeout");
        }
    }

    private async Task<ModelReply> ReadAsync(HttpResponseMessage response, string model, CancellationToken cancellationToken)
    {
        // The services say an empty wallet and a key's reached ceiling alike, with 402.
        if (response.StatusCode == HttpStatusCode.PaymentRequired)
        {
            LogOutOfCredit(logger, model);
            return Failed(model, ModelReply.OutOfCredit);
        }

        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            LogRefused(logger, model, status);
            return Failed(model, string.Create(CultureInfo.InvariantCulture, $"status_{status}"));
        }

        Answer? answer;
        try
        {
            // As UTF-8 whatever the headers call it, since JSON is nothing else and one misspelt charset would throw.
            answer = JsonSerializer.Deserialize<Answer>(await response.Content.ReadAsByteArrayAsync(cancellationToken), Json);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            LogNotAnAnswer(logger, model);
            return Failed(model, HowToAssistant.Unreadable);
        }

        var choice = answer?.Choices is [var first, ..] ? first : null;
        LogAnswered(logger, model, answer?.Usage?.PromptTokens, answer?.Usage?.CompletionTokens, choice?.FinishReason);
        return new ModelReply(model, choice?.Message?.Content, null, answer?.Usage?.PromptTokens, answer?.Usage?.CompletionTokens);
    }

    private static ModelReply Failed(string model, string failure) => new(model, null, failure, null, null);

    private sealed record Request(
        string Model,
        IReadOnlyList<Message> Messages,
        double Temperature,
        [property: JsonPropertyName("max_tokens")] int MaxTokens,
        [property: JsonPropertyName("response_format")] ResponseFormat ResponseFormat,
        [property: JsonPropertyName("reasoning_effort")] string? ReasoningEffort);

    private sealed record Message(string? Role, string? Content);

    private sealed record ResponseFormat(string Type);

    private sealed record Answer(IReadOnlyList<Choice>? Choices, Usage? Usage);

    private sealed record Choice(Message? Message, [property: JsonPropertyName("finish_reason")] string? FinishReason);

    private sealed record Usage(
        [property: JsonPropertyName("prompt_tokens")] int? PromptTokens,
        [property: JsonPropertyName("completion_tokens")] int? CompletionTokens);

    [LoggerMessage(Level = LogLevel.Information, Message = "The assistant's model {Model} answered: {InputTokens} tokens in, {OutputTokens} out, ended by {FinishReason}")]
    private static partial void LogAnswered(ILogger logger, string model, int? inputTokens, int? outputTokens, string? finishReason);

    [LoggerMessage(Level = LogLevel.Error, Message = "The assistant's model {Model} was not asked: the service's wallet is empty, or its key's ceiling is reached")]
    private static partial void LogOutOfCredit(ILogger logger, string model);

    [LoggerMessage(Level = LogLevel.Error, Message = "The assistant's service refused a question to {Model} with status {Status}")]
    private static partial void LogRefused(ILogger logger, string model, int status);

    [LoggerMessage(Level = LogLevel.Error, Message = "The assistant's service answered for {Model} with what is not an answer")]
    private static partial void LogNotAnAnswer(ILogger logger, string model);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The assistant's service could not be reached for {Model}: {Error}")]
    private static partial void LogUnreachable(ILogger logger, string model, HttpRequestError error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The assistant's model {Model} did not answer in {Seconds} seconds")]
    private static partial void LogTimedOut(ILogger logger, string model, double seconds);
}
