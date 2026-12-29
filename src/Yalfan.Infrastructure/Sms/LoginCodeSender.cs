using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// The login codes waiting to be sent, in memory only, never in the database, where the code
/// would be readable (ADR 0054). The login answer is given once a code is here; the
/// <see cref="LoginCodeDispatcher"/> sends it a moment later. Two lines, the store's apart (ADR 0099 point 14): anyone may
/// have a code sent there, and a hundred of them must not stand before the one the workshop's own person waits for. Unbounded: the limits on asking for
/// codes (five per IP in ten minutes, five per number in an hour; ADR 0008, ADR 0026; the store's ceiling, ADR 0099)
/// bound it.
/// </summary>
internal sealed class LoginCodeSender(IClock clock) : ILoginCodeSender
{
    private static readonly TimeSpan IdlePoll = TimeSpan.FromMilliseconds(10);

    private readonly Channel<LoginCodeToSend> _workshop = NewLine();
    private readonly Channel<LoginCodeToSend> _store = NewLine();

    private int _pending;

    /// <summary>The lines, each read by one sender of its own.</summary>
    public IReadOnlyList<ChannelReader<LoginCodeToSend>> Lines => [_workshop.Reader, _store.Reader];

    public void Send(SmsMessage loginCode, Guid? userId)
    {
        ArgumentNullException.ThrowIfNull(loginCode);
        if (!SmsKinds.IsLoginCode(loginCode.Kind))
        {
            throw new ArgumentException("Only a login code goes through memory; a business message is queued with its save (ADR 0054).", nameof(loginCode));
        }

        Interlocked.Increment(ref _pending);
        var line = loginCode.Kind == SmsKinds.StoreLoginCode ? _store : _workshop;
        if (!line.Writer.TryWrite(new LoginCodeToSend(loginCode, userId, clock.UtcNow)))
        {
            Interlocked.Decrement(ref _pending);
            throw new InvalidOperationException("The login code queue is closed: the API is stopping.");
        }
    }

    public async Task WhenIdleAsync(CancellationToken cancellationToken)
    {
        while (Volatile.Read(ref _pending) > 0)
        {
            await Task.Delay(IdlePoll, cancellationToken);
        }
    }

    /// <summary>Called by the dispatcher once a code is sent and recorded, or failed for good.</summary>
    public void Done() => Interlocked.Decrement(ref _pending);

    private static Channel<LoginCodeToSend> NewLine() =>
        Channel.CreateUnbounded<LoginCodeToSend>(new UnboundedChannelOptions { SingleReader = true });
}

/// <summary>
/// Sends the login codes as they arrive, one at a time in each line, each in a scope of its own, and records
/// each send (<see cref="SendLoginCode"/>). A send that throws (a bug, the database down) is
/// logged without the code and does not stop the next one.
/// </summary>
internal sealed partial class LoginCodeDispatcher(
    LoginCodeSender queue,
    IServiceScopeFactory scopes,
    ILogger<LoginCodeDispatcher> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(queue.Lines.Select(line => SendLineAsync(line, stoppingToken)));

    private async Task SendLineAsync(ChannelReader<LoginCodeToSend> line, CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var code in line.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<SendLoginCode>().SendAsync(code);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // An exception left out of here would stop the whole API (BackgroundService).
                    LogFailed(logger, exception, code.UserId, code.Message.Kind);
                }
                finally
                {
                    queue.Done();
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The API is stopping; a code still in memory is lost, and its person asks again.
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The {Kind} SMS for user {UserId} could not be sent or recorded")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid? userId, string kind);
}
