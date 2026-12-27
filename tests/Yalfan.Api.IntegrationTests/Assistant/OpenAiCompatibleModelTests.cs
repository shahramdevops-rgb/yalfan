using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Application.Assistant;
using Yalfan.Infrastructure;

namespace Yalfan.Api.IntegrationTests.Assistant;

/// <summary>
/// The model's adapter against a stand-in for its service, registered as the API registers it, so the client's settings
/// and its removed logging are tested too (ADR 0092).
/// </summary>
public sealed class OpenAiCompatibleModelTests
{
    private const string Question = "علی مریض شده کارش رو چیکار کنم";

    private static readonly ModelPrompt Prompt = new("the instructions", Question);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_question_is_posted_with_the_key_the_model_and_the_instructions()
    {
        var service = new StubModelService { Answer = () => StubModelService.Says("the answer") };
        await using var services = Services(service, new CapturingLoggerProvider());

        var reply = await services.GetRequiredService<IAssistantModel>().AskAsync(Prompt, Cancel);

        Assert.Equal(new ModelReply(StubModelService.Model, "the answer", null, 6100, 90), reply);
        var (request, body) = Assert.Single(service.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://models.example.ir/v1/chat/completions"), request.RequestUri);
        Assert.Equal($"Bearer {StubModelService.ApiKey}", request.Headers.Authorization!.ToString());
        Assert.Equal(StubModelService.Model, (string?)body["model"]);
        Assert.Equal(["system", "user"], body["messages"]!.AsArray().Select(message => (string?)message!["role"]));
        Assert.Equal(["the instructions", Question], body["messages"]!.AsArray().Select(message => (string?)message!["content"]));
        Assert.Equal(2000, (int?)body["max_tokens"]);
        Assert.Equal("json_object", (string?)body["response_format"]!["type"]);

        // Not every service takes it, so it is sent only when it is set.
        Assert.False(body.AsObject().ContainsKey("reasoning_effort"));
    }

    [Fact]
    public async Task How_long_a_model_may_think_is_a_setting()
    {
        var service = new StubModelService();
        await using var services = Services(service, new CapturingLoggerProvider(), new() { ["Assistant:ReasoningEffort"] = "low" });

        await services.GetRequiredService<IAssistantModel>().AskAsync(Prompt, Cancel);

        Assert.Equal("low", (string?)Assert.Single(service.Requests).Body["reasoning_effort"]);
    }

    [Theory]
    [InlineData(402, ModelReply.OutOfCredit)]
    [InlineData(401, "status_401")]
    [InlineData(429, "status_429")]
    [InlineData(503, "status_503")]
    public async Task A_refusal_comes_back_as_a_reason_and_is_not_asked_again(int status, string failure)
    {
        var service = new StubModelService { Answer = () => StubModelService.Status((HttpStatusCode)status) };
        await using var services = Services(service, new CapturingLoggerProvider());

        var reply = await services.GetRequiredService<IAssistantModel>().AskAsync(Prompt, Cancel);

        Assert.Equal(failure, reply.Failure);
        Assert.Null(reply.Text);
        Assert.Single(service.Requests);
    }

    [Fact]
    public async Task A_service_that_cannot_be_reached_or_does_not_answer_is_a_reason_too()
    {
        var unreachable = new StubModelService { Answer = () => throw new HttpRequestException(HttpRequestError.NameResolutionError, "No such host.") };
        await using (var services = Services(unreachable, new CapturingLoggerProvider()))
        {
            Assert.Equal("network", (await services.GetRequiredService<IAssistantModel>().AskAsync(Prompt, Cancel)).Failure);
        }

        await using (var services = Services(new StubModelService { Hang = true }, new CapturingLoggerProvider(), timeout: TimeSpan.FromMilliseconds(50)))
        {
            Assert.Equal("timeout", (await services.GetRequiredService<IAssistantModel>().AskAsync(Prompt, Cancel)).Failure);
        }
    }

    [Theory]
    [InlineData("<html>a gateway's page</html>", HowToAssistant.Unreadable)]
    [InlineData("""{"choices":[]}""", null)]
    [InlineData("{}", null)]
    [InlineData("""{"choices":[{"message":{"content":"half \ud83d of a pair"}}]}""", HowToAssistant.Unreadable)]
    public async Task An_answer_in_another_shape_has_no_text(string body, string? failure)
    {
        var service = new StubModelService { Answer = () => StubModelService.Status(HttpStatusCode.OK, body) };
        await using var services = Services(service, new CapturingLoggerProvider());

        var reply = await services.GetRequiredService<IAssistantModel>().AskAsync(Prompt, Cancel);

        Assert.Equal(failure, reply.Failure);
        Assert.Null(reply.Text);
    }

    [Fact]
    public async Task An_answer_is_read_whatever_charset_its_header_names()
    {
        // «utf8» is no name .NET knows, and the question is already paid for.
        var service = new StubModelService
        {
            Answer = () =>
            {
                var says = StubModelService.Says("پاسخ");
                says.Content.Headers.Remove("Content-Type");
                says.Content.Headers.TryAddWithoutValidation("Content-Type", "application/json; charset=utf8");
                return says;
            },
        };
        await using var services = Services(service, new CapturingLoggerProvider());

        Assert.Equal("پاسخ", (await services.GetRequiredService<IAssistantModel>().AskAsync(Prompt, Cancel)).Text);
    }

    [Fact]
    public async Task Neither_the_key_nor_the_question_nor_the_answer_reaches_a_log()
    {
        const string answer = "a sentence of the model";
        var logs = new CapturingLoggerProvider();
        var service = new StubModelService { Answer = () => StubModelService.Says(answer) };
        await using var services = Services(service, logs);
        var model = services.GetRequiredService<IAssistantModel>();

        await model.AskAsync(Prompt, Cancel);
        service.Answer = () => StubModelService.Status(HttpStatusCode.Unauthorized, $$"""{"error":{"message":"bad key {{StubModelService.ApiKey}}"} }""");
        await model.AskAsync(Prompt, Cancel);
        service.Answer = () => StubModelService.Status(HttpStatusCode.OK, $"{Question} {answer}");
        await model.AskAsync(Prompt, Cancel);
        service.Answer = () => throw new HttpRequestException(HttpRequestError.ConnectionError, $"{StubModelService.ApiKey} {Question}");
        await model.AskAsync(Prompt, Cancel);

        Assert.Contains(logs.Lines, line => line.Contains("6100 tokens in, 90 out", StringComparison.Ordinal));
        Assert.Contains(logs.Lines, line => line.Contains("status 401", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains(StubModelService.ApiKey, StringComparison.Ordinal)
            || line.Contains(Question, StringComparison.Ordinal)
            || line.Contains(answer, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Assistant:ApiKey", "")]
    [InlineData("Assistant:ApiKey", "px-key with a space")]
    [InlineData("Assistant:Model", null)]
    [InlineData("Assistant:Url", null)]
    [InlineData("Assistant:Url", "models.example.ir/v1")]
    [InlineData("Assistant:Url", "http://models.example.ir/v1")]
    [InlineData("Assistant:QuestionsPerDay", "0")]
    [InlineData("Assistant:MaxTokens", "-1")]
    public async Task Without_a_whole_setting_it_is_off_and_nothing_is_sent(string setting, string? value)
    {
        // Off, and not a reason for the API not to start: the panel is worth more than its assistant.
        var service = new StubModelService();
        await using var services = Services(service, new CapturingLoggerProvider(), new() { [setting] = value });
        var model = services.GetRequiredService<IAssistantModel>();

        Assert.False(model.IsOn);
        await Assert.ThrowsAsync<InvalidOperationException>(() => model.AskAsync(Prompt, Cancel));
        Assert.Empty(service.Requests);
    }

    [Fact]
    public async Task A_stand_in_on_this_machine_needs_no_https()
    {
        await using var services = Services(new StubModelService(), new CapturingLoggerProvider(), new() { ["Assistant:Url"] = "http://localhost:5099/v1" });

        Assert.True(services.GetRequiredService<IAssistantModel>().IsOn);
    }

    private static ServiceProvider Services(
        StubModelService service,
        CapturingLoggerProvider logs,
        Dictionary<string, string?>? overrides = null,
        TimeSpan? timeout = null)
    {
        var settings = new Dictionary<string, string?>(StubModelService.Settings);
        foreach (var (key, value) in overrides ?? [])
        {
            settings[key] = value;
        }

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = "Production" });
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        services.AddHttpClient(nameof(IAssistantModel), client =>
            {
                if (timeout is not null)
                {
                    client.Timeout = timeout.Value;
                }
            })
            .ConfigurePrimaryHttpMessageHandler(() => service);
        return services.BuildServiceProvider();
    }
}
