using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Yalfan.Application.Assistant;

namespace Yalfan.Infrastructure.Assistant;

/// <summary>
/// The assistant's background worker (ADR 0092): says in the log as the API starts whether the assistant is on, and if
/// not what is missing, then forgets the old questions, at once and once a day. It runs with the assistant off as well,
/// so switching it off does not keep the last questions for good.
/// </summary>
internal sealed partial class AssistantKeeper(
    IServiceScopeFactory scopes,
    IOptionsMonitor<AssistantOptions> options,
    ILogger<AssistantKeeper> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.CurrentValue;
        if (settings.Missing() is { } missing)
        {
            LogOff(logger, missing);
        }
        else
        {
            LogOn(logger, settings.Model!, settings.Url!);
        }

        using var timer = new PeriodicTimer(Every);
        try
        {
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var forgotten = await scope.ServiceProvider.GetRequiredService<ForgetOldQuestions>().RunAsync(stoppingToken);
                    if (forgotten > 0)
                    {
                        LogForgotten(logger, forgotten);
                    }
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // Nothing waits for it, so the next day's is soon enough; left out of here it would stop the API.
                    LogForgettingFailed(logger, exception);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The API is stopping; it starts with this again.
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The assistant is on: {Model} at {Url}")]
    private static partial void LogOn(ILogger logger, string model, string url);

    [LoggerMessage(Level = LogLevel.Information, Message = "The assistant is off: {Missing}")]
    private static partial void LogOff(ILogger logger, string missing);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} old questions to the assistant were forgotten")]
    private static partial void LogForgotten(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "The assistant's old questions could not be forgotten; the next day tries again")]
    private static partial void LogForgettingFailed(ILogger logger, Exception exception);
}
