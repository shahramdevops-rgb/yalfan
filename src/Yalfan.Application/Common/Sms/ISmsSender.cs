using Yalfan.Domain.Common;
using Yalfan.Domain.Notifications;

namespace Yalfan.Application.Common.Sms;

/// <summary>
/// Sends an SMS through the configured provider. A message is a kind plus values; the provider
/// adapter words it from the application's own text, never from a template registered with the
/// provider, so changing the text needs no one's approval (ADR 0044).
/// </summary>
public interface ISmsSender
{
    /// <summary>The provider's name, as each <see cref="SentSms"/> row records it.</summary>
    string Name { get; }

    /// <summary>
    /// Hands the message to the provider. A refusal, a timeout or an unreachable provider comes
    /// back in the receipt, not as an exception, so the caller always records what happened and
    /// keeps its own answer (ADR 0044). Only a bug throws.
    /// </summary>
    Task<SmsReceipt> SendAsync(SmsMessage message, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the provider whether these messages, by its own ids, reached the phone (ADR 0054). A
    /// message it says nothing about is left out; a provider that cannot be asked gives an empty
    /// list, logged here, and the messages are asked about again later. Only a bug throws.
    /// </summary>
    Task<IReadOnlyList<SmsDeliveryReport>> CheckAsync(IReadOnlyCollection<string> providerMessageIds, CancellationToken cancellationToken);
}

/// <summary>
/// A kind plus the values it is worded from. <paramref name="LocalId"/> is our own id for a queued
/// message, sent with it so a try after an answer that did not come back is never sent twice
/// (ADR 0054); a login code has none, as it is never tried again.
/// </summary>
public sealed record SmsMessage(MobileNumber To, string Kind, IReadOnlyDictionary<string, string> Values, long? LocalId = null);

/// <summary>
/// What the provider said: accepted, with its own id for the message when it gives one, or
/// failed, with a short reason (the provider's status code, <c>timeout</c>, <c>network</c>).
/// A failure is worth trying again unless it is the message's own fault (<see cref="Refused"/>).
/// </summary>
public sealed record SmsReceipt(string Provider, string? ProviderMessageId, string? Failure, bool Retryable)
{
    public bool IsAccepted => Failure is null;

    public static SmsReceipt Accepted(string provider, string? providerMessageId) => new(provider, providerMessageId, null, false);

    /// <summary>The provider or its settings failed (unreachable, busy, out of credit): tried again later.</summary>
    public static SmsReceipt Failed(string provider, string failure) => new(provider, null, failure, true);

    /// <summary>The message itself is refused (its number, its text): trying again cannot help.</summary>
    public static SmsReceipt Refused(string provider, string failure) => new(provider, null, failure, false);
}

/// <summary>Where one message is, as the provider said, with its own status code.</summary>
public sealed record SmsDeliveryReport(string ProviderMessageId, SmsDelivery Delivery, string Code);
