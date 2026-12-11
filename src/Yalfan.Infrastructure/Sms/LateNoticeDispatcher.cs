using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Yalfan.Application.Notifications;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// The late messages' background worker (task 10.5b, ADR 0057), beside the SMS queue's: every
/// minute it asks whether the day's run is due (<see cref="ILateNoticeRun"/>), which runs it once a
/// workshop day from 09:00. Asking every minute, rather than sleeping until 09:00, keeps it right
/// across a restart or a clock that moved: what is due is read from the clock (IClock) and the day's
/// row, and an hour outside the day's run costs no query. The messages it queues go out with the
/// queue's next round. Runs never overlap: each is awaited before the next tick.
/// </summary>
internal sealed partial class LateNoticeDispatcher(
    IServiceScopeFactory scopes,
    ILogger<LateNoticeDispatcher> logger) : BackgroundService
{
    /// <summary>How often it asks whether the day's run is due.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every);
        try
        {
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ILateNoticeRun>().RunIfDueAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // A database that cannot be reached, or a bug: nothing was saved, so the next
                    // minute tries the day again. An exception left out of here would stop the API.
                    LogRunFailed(logger, exception);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The API is stopping; the day's row says whether today's run is done.
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The day's late messages failed; the next minute tries again")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);
}
