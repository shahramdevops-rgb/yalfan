using System.Collections.Concurrent;
using System.Globalization;
using Yalfan.Application.Common.Sms;

namespace Yalfan.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Keeps every SMS instead of sending it, so a test can read the login code, and answers as a
/// provider would: accepted with an id of its own, or failed for a number the test named.
/// </summary>
public sealed class CapturingSmsSender : ISmsSender
{
    public const string Name = "Test";

    private readonly ConcurrentQueue<SmsMessage> _sent = new();
    private readonly ConcurrentDictionary<string, string> _failures = new();
    private readonly ConcurrentDictionary<string, bool> _cancellable = new();
    private long _nextId;

    public Task<SmsReceipt> SendAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        _sent.Enqueue(message);
        _cancellable[message.To.Value] = cancellationToken.CanBeCanceled;
        if (_failures.TryGetValue(message.To.Value, out var failure))
        {
            return Task.FromResult(SmsReceipt.Failed(Name, failure));
        }

        var id = Interlocked.Increment(ref _nextId).ToString(CultureInfo.InvariantCulture);
        return Task.FromResult(SmsReceipt.Accepted(Name, id));
    }

    /// <summary>From now on the provider does not take messages to this number, answering this reason.</summary>
    public void FailFor(string mobile, string failure) => _failures[mobile] = failure;

    /// <summary>Whether the last send to this number could have been cancelled, as a dropped request would.</summary>
    public bool CouldBeCancelled(string mobile) => _cancellable[mobile];

    /// <summary>The login codes of this kind sent to this number: the panel's, or the app's (ADR 0046).</summary>
    public int CountFor(string mobile, string kind = SmsKinds.LoginCode) => LoginCodes(mobile, kind).Count();

    public string LastCodeFor(string mobile, string kind = SmsKinds.LoginCode) =>
        LoginCodes(mobile, kind).LastOrDefault() ?? throw new InvalidOperationException($"No {kind} was sent to {mobile}.");

    /// <summary>Every message sent to this number, whatever its kind.</summary>
    public int AllCountFor(string mobile) => _sent.Count(message => message.To.Value == mobile);

    private IEnumerable<string> LoginCodes(string mobile, string kind) => _sent
        .Where(message => message.To.Value == mobile && message.Kind == kind)
        .Select(message => message.Values["code"]);
}
