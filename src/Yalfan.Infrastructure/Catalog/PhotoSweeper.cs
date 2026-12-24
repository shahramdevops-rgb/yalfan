using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Yalfan.Infrastructure.Catalog;

/// <summary>
/// The photos' background worker (task 11.4m, ADR 0083): a <see cref="PhotoSweep"/> as the API starts, then
/// one a day. As it starts, because a server released every day would never reach a day's wait. When the last one
/// ran is kept nowhere: one too many finds nothing to do.
/// </summary>
internal sealed partial class PhotoSweeper(
    IServiceScopeFactory scopes,
    ILogger<PhotoSweeper> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromHours(24);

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
                    await scope.ServiceProvider.GetRequiredService<PhotoSweep>().RunAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // A database that cannot be reached, or a bug: nothing waits for a sweep, so the next
                    // day's is soon enough. An exception left out of here would stop the API.
                    LogSweepFailed(logger, exception);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The API is stopping; it sweeps again when it starts.
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The photos' folders could not be looked through; the next day tries again")]
    private static partial void LogSweepFailed(ILogger logger, Exception exception);
}
