using System.Collections.Concurrent;
using System.Globalization;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Notifications;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Keeps every SMS instead of sending it, so a test can read the login code, and answers as a
/// provider would: accepted with an id of its own, or failed for a number the test named; asked
/// where its messages are, delivered unless the test said otherwise. Login codes are sent a moment
/// after the login answers (ADR 0054), so every read first waits for the codes handed over to be
/// sent, through <see cref="WaitForLoginCodes"/>, which the API's factory sets. Each message is
/// worded first, as the real adapters word it, so one whose values cannot be worded throws here too.
/// </summary>
public sealed class CapturingSmsSender : ISmsSender
{
    public const string Name = "Test";

    private static readonly SmsHosts Hosts = new("panel.test", "app.test", "store.test");

    private readonly ConcurrentQueue<SmsMessage> _sent = new();
    private readonly ConcurrentDictionary<string, SmsReceipt> _failures = new();
    private readonly ConcurrentDictionary<string, bool> _cancellable = new();
    private readonly ConcurrentDictionary<string, TaskCompletionSource> _held = new();
    private readonly ConcurrentDictionary<string, SmsDeliveryReport?> _deliveries = new();
    private long _nextId;

    string ISmsSender.Name => Name;

    /// <summary>Waits until every login code handed over has been sent and recorded.</summary>
    public Action? WaitForLoginCodes { get; set; }

    /// <summary>How many times it was asked where its messages are, and the ids each time.</summary>
    public ConcurrentQueue<IReadOnlyCollection<string>> Checks { get; } = new();

    /// <summary>When set, every report is given twice in one answer, as a provider might.</summary>
    public bool RepeatReports { get; set; }

    public async Task<SmsReceipt> SendAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        _ = SmsTexts.For(message, Hosts);
        if (_held.TryGetValue(message.To.Value, out var hold))
        {
            await hold.Task;
        }

        _sent.Enqueue(message);
        _cancellable[message.To.Value] = cancellationToken.CanBeCanceled;
        if (_failures.TryGetValue(message.To.Value, out var failure))
        {
            return failure;
        }

        var id = Interlocked.Increment(ref _nextId).ToString(CultureInfo.InvariantCulture);
        return SmsReceipt.Accepted(Name, $"{message.To.Value}-{id}");
    }

    public Task<IReadOnlyList<SmsDeliveryReport>> CheckAsync(IReadOnlyCollection<string> providerMessageIds, CancellationToken cancellationToken)
    {
        Checks.Enqueue(providerMessageIds);
        var reports = providerMessageIds
            .Select(id => _deliveries.TryGetValue(MobileOf(id), out var report)
                ? report is null ? null : report with { ProviderMessageId = id }
                : new SmsDeliveryReport(id, SmsDelivery.Delivered, "10"))
            .OfType<SmsDeliveryReport>()
            .SelectMany(report => RepeatReports ? new[] { report, report } : [report])
            .ToList();
        return Task.FromResult<IReadOnlyList<SmsDeliveryReport>>(reports);
    }

    /// <summary>From now on the provider does not take messages to this number, answering this reason.</summary>
    public void FailFor(string mobile, string failure) => _failures[mobile] = SmsReceipt.Failed(Name, failure);

    /// <summary>From now on the provider refuses messages to this number for good (a number it does not accept).</summary>
    public void RefuseFor(string mobile, string failure) => _failures[mobile] = SmsReceipt.Refused(Name, failure);

    /// <summary>The provider takes messages to this number again.</summary>
    public void SucceedFor(string mobile) => _failures.TryRemove(mobile, out _);

    /// <summary>Holds every send to this number until <see cref="Release"/>, as a slow provider would.</summary>
    public void HoldFor(string mobile) => _held[mobile] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Release(string mobile)
    {
        if (_held.TryRemove(mobile, out var hold))
        {
            hold.SetResult();
        }
    }

    /// <summary>Asked about messages to this number, the provider answers this; null: it says nothing about them.</summary>
    public void DeliveryFor(string mobile, SmsDelivery? delivery, string code = "4") =>
        _deliveries[mobile] = delivery is null ? null : new SmsDeliveryReport(string.Empty, delivery.Value, code);

    /// <summary>Whether the last send to this number could have been cancelled, as a dropped request would.</summary>
    public bool CouldBeCancelled(string mobile)
    {
        WaitForLoginCodes?.Invoke();
        return _cancellable[mobile];
    }

    /// <summary>The login codes of this kind sent to this number: the panel's, the app's (ADR 0046) or the store's (ADR 0099).</summary>
    public int CountFor(string mobile, string kind = SmsKinds.LoginCode) => LoginCodes(mobile, kind).Count();

    public string LastCodeFor(string mobile, string kind = SmsKinds.LoginCode) =>
        LoginCodes(mobile, kind).LastOrDefault() ?? throw new InvalidOperationException($"No {kind} was sent to {mobile}.");

    /// <summary>Every message sent to this number, whatever its kind.</summary>
    public int AllCountFor(string mobile)
    {
        WaitForLoginCodes?.Invoke();
        return _sent.Count(message => message.To.Value == mobile);
    }

    /// <summary>Every message sent to this number, in order, without waiting for login codes.</summary>
    public IReadOnlyList<SmsMessage> SentTo(string mobile) => [.. _sent.Where(message => message.To.Value == mobile)];

    private static string MobileOf(string providerMessageId) => providerMessageId.Split('-')[0];

    private IEnumerable<string> LoginCodes(string mobile, string kind)
    {
        WaitForLoginCodes?.Invoke();
        return _sent
            .Where(message => message.To.Value == mobile && message.Kind == kind)
            .Select(message => message.Values["code"]);
    }
}
