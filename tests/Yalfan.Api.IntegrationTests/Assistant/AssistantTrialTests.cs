using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Yalfan.Application;
using Yalfan.Application.Assistant;
using Yalfan.Infrastructure;
using Yalfan.Infrastructure.Assistant;

namespace Yalfan.Api.IntegrationTests.Assistant;

/// <summary>The trial of a model (<c>try-assistant</c>, ADR 0092) against a stand-in: each verdict, and no database.</summary>
public sealed class AssistantTrialTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("yalfan-trial-").FullName;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Each_answer_is_judged_by_the_pieces_its_question_expects()
    {
        // The model says the same to all of them: the first piece is right for some, near for others.
        var service = new StubModelService { Answer = () => StubModelService.Says("""{"pieces":["pay","settle"],"answer":""}""") };
        var questions = await FileAsync("""
            [{"question":"پولش را بدهم","expects":["pay"]},
             {"question":"حسابش را صاف کنم","expects":["settle"]},
             {"question":"کاغذش گم شده","expects":["print-slip"]},
             {"question":"هوا چطوره","expects":[]}]
            """);
        var reportPath = Path.Combine(_directory, "new", "report.json");
        await using var services = Services(service);

        Assert.Null(AssistantTrial.Missing(services));
        var report = await AssistantTrial.RunAsync(services, questions, reportPath, Cancel);

        Assert.Equal(
            [TrialVerdict.Right, TrialVerdict.NotFirst, TrialVerdict.Wrong, TrialVerdict.MadeUp],
            report.Results.Select(result => result.Verdict));
        Assert.Contains("پولش را بدهم", await File.ReadAllTextAsync(reportPath, Cancel), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_first_question_that_fails_ends_the_trial_at_once()
    {
        var service = new StubModelService { Answer = () => StubModelService.Status(System.Net.HttpStatusCode.PaymentRequired) };
        var questions = await FileAsync("""[{"question":"یک","expects":[]},{"question":"دو","expects":[]}]""");
        await using var services = Services(service);

        var report = await AssistantTrial.RunAsync(services, questions, Path.Combine(_directory, "report.json"), Cancel);

        Assert.Equal(ModelReply.OutOfCredit, Assert.Single(report.Results).Failure);
        Assert.Equal(2, report.Questions);
        Assert.Single(service.Requests);
    }

    [Fact]
    public async Task A_question_expecting_a_piece_that_is_not_there_stops_it_before_anything_is_paid_for()
    {
        var service = new StubModelService();
        await using var services = Services(service);
        var questions = await FileAsync("""[{"question":"یک","expects":["fly-a-plane"]}]""");

        var stopped = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AssistantTrial.RunAsync(services, questions, Path.Combine(_directory, "report.json"), Cancel));

        Assert.Contains("fly-a-plane", stopped.Message, StringComparison.Ordinal);
        Assert.Empty(service.Requests);
    }

    private async Task<string> FileAsync(string questions)
    {
        var path = Path.Combine(_directory, "questions.json");
        await File.WriteAllTextAsync(path, questions, Cancel);
        return path;
    }

    private static ServiceProvider Services(StubModelService service)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = "Production" });
        services.AddApplication();
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(StubModelService.Settings).Build());
        services.AddHttpClient(nameof(IAssistantModel)).ConfigurePrimaryHttpMessageHandler(() => service);
        return services.BuildServiceProvider();
    }
}
