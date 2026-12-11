using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Yalfan.Application.Common.Sms;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// The SMS queue's background worker (ADR 0054): every few seconds a round sends the queued
/// messages that are due and asks the provider about the ones on their way
/// (<see cref="SmsQueueWork"/>). Rounds never overlap, whether the timer or a test starts them,
/// so a message is never handed to the provider twice by this API. The wait between rounds is real
/// time; what is due is read from the clock (IClock).
/// </summary>
internal sealed partial class SmsQueueDispatcher(
    IServiceScopeFactory scopes,
    ILogger<SmsQueueDispatcher> logger) : BackgroundService
{
    /// <summary>
    /// How often a round runs: a notice goes a few seconds after its event, and an empty round is
    /// two small queries on indexed columns.
    /// </summary>
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _oneRound = new(1, 1);

    /// <summary>One round now, after the one running, if any. The tests call it to run a round when they choose.</summary>
    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await _oneRound.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var work = scope.ServiceProvider.GetRequiredService<SmsQueueWork>();
            await work.SendDueAsync(cancellationToken);
            await work.CheckDeliveriesAsync(cancellationToken);
        }
        finally
        {
            _oneRound.Release();
        }
    }

    public override void Dispose()
    {
        _oneRound.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every);
        try
        {
            do
            {
                try
                {
                    await RunOnceAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // A database that cannot be reached, or a bug: the next round tries again. An
                    // exception left out of here would stop the whole API (BackgroundService).
                    LogRoundFailed(logger, exception);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The API is stopping; the queue is in the database and the next start goes on with it.
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A round of the SMS queue failed; the next round tries again")]
    private static partial void LogRoundFailed(ILogger logger, Exception exception);
}
