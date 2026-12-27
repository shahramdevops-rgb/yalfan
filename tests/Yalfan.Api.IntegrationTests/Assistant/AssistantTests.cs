using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Application.Assistant;
using Yalfan.Domain.Assistant;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Assistant;

/// <summary>
/// The panel's assistant (task 3.11, ADR 0092) through the API, its model a stand-in: a question answered by pieces of
/// the how-to, «not there», each way it can fail, the day's limit, and what is kept of a question and for how long.
/// Each test asks through an API of its own on the class's database, and counts only its own questions.
/// </summary>
public sealed class AssistantTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Status = "/panel/assistant";
    private const string Questions = "/panel/assistant/questions";

    [Theory]
    [InlineData(Role.Owner)]
    [InlineData(Role.Manager)]
    [InlineData(Role.Operator)]
    public async Task Every_staff_role_asks_and_gets_the_how_tos_pieces(Role role)
    {
        var service = new StubModelService
        {
            Answer = () => StubModelService.Says("""{"pieces":["move-work","print-slip"],"answer":"کارش را به نفر دیگری بدهید."}"""),
        };
        await using var api = Api(service);
        using var client = await ClientAsync(api, role);

        Assert.True((await (await client.GetAsync(Status, Cancel)).Body()).GetProperty("isOn").GetBoolean());
        var question = Unique("  علي مریض   شده ");
        var answer = await (await AskAsync(client, question)).Body();

        Assert.Equal(["move-work", "print-slip"], answer.GetProperty("pieces").EnumerateArray().Select(piece => piece.GetString()));
        Assert.Equal("کارش را به نفر دیگری بدهید.", answer.GetProperty("answer").GetString());

        // The question went as it is kept, and the how-to with it came from the API and not from the client.
        var kept = await KeptAsync(question);
        var messages = Assert.Single(service.Requests).Body["messages"]!.AsArray();
        Assert.Equal(kept.Question, (string?)messages[1]!["content"]);
        Assert.Contains("[move-work]", (string?)messages[0]!["content"], StringComparison.Ordinal);
        Assert.StartsWith("علی مریض شده", kept.Question, StringComparison.Ordinal);
        Assert.Equal(AssistantOutcome.Answered, kept.Outcome);
        Assert.Equal((StubModelService.Model, 6100, 90), (kept.Model, kept.InputTokens, kept.OutputTokens));
    }

    [Fact]
    public async Task A_contractor_and_someone_logged_out_do_not_reach_it()
    {
        await using var api = Api(new StubModelService());
        using var stranger = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync(Status, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await AskAsync(stranger, "چطور کار بدهم؟")).StatusCode);

        using var office = await factory.CreateClientAsAsync(Role.Operator);
        using var contractor = await factory.NewAppContractorAsync(office);
        Assert.Equal(HttpStatusCode.Forbidden, (await contractor.App.GetAsync(Status, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AskAsync(contractor.App, "چطور کار بدهم؟")).StatusCode);
    }

    [Fact]
    public async Task What_the_how_to_does_not_hold_is_an_answer_with_no_piece()
    {
        var service = new StubModelService { Answer = () => StubModelService.Says("""{"pieces":[],"answer":"هوا آفتابی است."}""") };
        await using var api = Api(service);
        using var client = await ClientAsync(api, Role.Operator);

        var question = Unique("هوا فردا چطوره");
        var response = await AskAsync(client, question);
        var answer = await response.Body();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, answer.GetProperty("pieces").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("answer").ValueKind);
        Assert.Equal(AssistantOutcome.NotInHowTo, (await KeptAsync(question)).Outcome);
    }

    [Theory]
    [InlineData(402, "assistant.out_of_credit", "out_of_credit")]
    [InlineData(503, "assistant.unavailable", "status_503")]
    [InlineData(200, "assistant.unavailable", "unreadable")]
    public async Task Each_way_it_fails_has_its_code_and_is_kept_with_its_reason(int status, string code, string failure)
    {
        var service = new StubModelService
        {
            Answer = () => status == 200 ? StubModelService.Says("یک شعر") : StubModelService.Status((HttpStatusCode)status),
        };
        await using var api = Api(service);
        using var client = await ClientAsync(api, Role.Operator);

        var question = Unique("چطور کار بدهم");
        var response = await AskAsync(client, question);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(code, await response.ErrorCode());
        var kept = await KeptAsync(question);
        Assert.Equal((AssistantOutcome.Failed, failure), (kept.Outcome, kept.Failure));
    }

    [Fact]
    public async Task Without_a_service_it_is_off_and_the_panel_runs()
    {
        // The class's own API has no key, as every panel until a service is chosen.
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        Assert.False((await (await client.GetAsync(Status, Cancel)).Body()).GetProperty("isOn").GetBoolean());
        var question = Unique("چطور کار بدهم");
        var response = await AskAsync(client, question);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("assistant.off", await response.ErrorCode());
        Assert.False(await AnyKeptAsync(question));
    }

    [Theory]
    [InlineData(null, "assistant.question_required")]
    [InlineData(" \n ", "assistant.question_required")]
    [InlineData("\0", "assistant.question_required")]
    [InlineData("long", "assistant.question_too_long")]
    public async Task A_question_is_checked_before_anything_is_paid_for(string? question, string code)
    {
        var service = new StubModelService();
        await using var api = Api(service);
        using var client = await ClientAsync(api, Role.Operator);

        var response = await AskAsync(client, question == "long" ? new string('س', 301) : question);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single((await response.Body()).GetProperty("errors").EnumerateArray());
        Assert.Equal(("question", code), (error.GetProperty("field").GetString(), error.GetProperty("code").GetString()));
        Assert.Empty(service.Requests);
    }

    [Fact]
    public async Task A_question_whose_page_was_closed_is_paid_for_and_so_is_counted()
    {
        using var closed = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var service = new StubModelService
        {
            Answer = () =>
            {
                closed.Cancel();
                return StubModelService.Says("""{"pieces":["pay"],"answer":""}""");
            },
        };
        await using var api = Api(service);
        using var client = await ClientAsync(api, Role.Operator);
        var question = Unique("پولش را بدهم");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.PostAsJsonAsync(Questions, new { question }, closed.Token));

        for (var tries = 0; tries < 50 && !await AnyKeptAsync(question); tries++)
        {
            await Task.Delay(100, Cancel);
        }

        Assert.Equal(AssistantOutcome.Answered, (await KeptAsync(question)).Outcome);
    }

    [Fact]
    public async Task Past_the_days_questions_nothing_more_is_asked_until_they_are_a_day_old()
    {
        // The day's questions so far are the other tests' too, so the limit is set just above them.
        var before = await CountOfTheDayAsync();
        var service = new StubModelService { Answer = () => StubModelService.Status(HttpStatusCode.ServiceUnavailable) };
        await using var api = Api(service, new() { ["Assistant:QuestionsPerDay"] = $"{before + 1}" });
        using var client = await ClientAsync(api, Role.Operator);

        // One that failed may be paid for too, so it counts.
        Assert.Equal("assistant.unavailable", await (await AskAsync(client, Unique("یک"))).ErrorCode());
        service.Answer = () => StubModelService.Says("""{"pieces":["pay"],"answer":""}""");
        var refused = await AskAsync(client, Unique("دو"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("assistant.day_limit", await refused.ErrorCode());
        Assert.Single(service.Requests);

        factory.Time.Advance(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(1));
        using var nextDay = await ClientAsync(api, Role.Operator);
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(nextDay, Unique("سه"))).StatusCode);
    }

    [Fact]
    public async Task A_question_is_forgotten_after_ninety_days_and_the_audit_never_had_it()
    {
        var now = factory.Time.GetUtcNow();
        var old = Unique("کهنه");
        var recent = Unique("تازه");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var use = new ModelUse(StubModelService.Model, null, null);
            db.AssistantQuestions.Add(AssistantQuestion.Answered(old, ["pay"], null, use, now - AssistantQuestion.KeptFor - TimeSpan.FromMinutes(1)));
            db.AssistantQuestions.Add(AssistantQuestion.Answered(recent, ["pay"], null, use, now - AssistantQuestion.KeptFor + TimeSpan.FromHours(1)));
            await db.SaveChangesAsync(Cancel);

            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<ForgetOldQuestions>().RunAsync(Cancel));
        }

        Assert.False(await AnyKeptAsync(old));
        Assert.True(await AnyKeptAsync(recent));

        await using var after = factory.Services.CreateAsyncScope();
        var audit = after.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries;
        Assert.False(await audit.AnyAsync(entry => entry.EntityType == "assistant_questions", Cancel));
    }

    [Fact]
    public async Task The_api_forgets_the_old_ones_as_it_starts_with_or_without_an_assistant()
    {
        var old = Unique("کهنه");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AssistantQuestions.Add(AssistantQuestion.Answered(
                old, ["pay"], null, new ModelUse(StubModelService.Model, null, null),
                factory.Time.GetUtcNow() - AssistantQuestion.KeptFor - TimeSpan.FromMinutes(1)));
            await db.SaveChangesAsync(Cancel);
        }

        await using var starting = Api(new StubModelService(), new() { ["Assistant:ApiKey"] = string.Empty });
        using var client = starting.CreateClient();

        for (var tries = 0; tries < 50 && await AnyKeptAsync(old); tries++)
        {
            await Task.Delay(100, Cancel);
        }

        Assert.False(await AnyKeptAsync(old));
    }

    private static Task<HttpResponseMessage> AskAsync(HttpClient client, string? question) =>
        client.PostAsJsonAsync(Questions, new { question }, Cancel);

    /// <summary>A question no other test asks, so a test finds its own row.</summary>
    private static string Unique(string question) => $"{question} {Guid.NewGuid():N}";

    private WebApplicationFactory<Program> Api(StubModelService service, Dictionary<string, string>? overrides = null) =>
        factory.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in StubModelService.Settings)
            {
                builder.UseSetting(key, value);
            }

            foreach (var (key, value) in overrides ?? [])
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
                services.AddHttpClient(nameof(IAssistantModel)).ConfigurePrimaryHttpMessageHandler(() => service));
        });

    /// <summary>A new user of this role, logged in at the class's own API and asking at <paramref name="api"/>, which shares its key and database.</summary>
    private async Task<HttpClient> ClientAsync(WebApplicationFactory<Program> api, Role role)
    {
        using var login = factory.CreateBrowserClient();
        var session = await factory.LoginAsync(login, await factory.CreateUserAsync(role));
        var client = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return client;
    }

    private async Task<AssistantQuestion> KeptAsync(string question)
    {
        var id = question[^32..];
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AssistantQuestions.AsNoTracking()
            .SingleAsync(row => row.Question.EndsWith(id), Cancel);
    }

    private async Task<bool> AnyKeptAsync(string question)
    {
        var id = question[^32..];
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AssistantQuestions
            .AnyAsync(row => row.Question.EndsWith(id), Cancel);
    }

    private async Task<int> CountOfTheDayAsync()
    {
        var since = factory.Time.GetUtcNow() - TimeSpan.FromHours(24);
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AssistantQuestions
            .CountAsync(row => row.AskedAt > since, Cancel);
    }
}
