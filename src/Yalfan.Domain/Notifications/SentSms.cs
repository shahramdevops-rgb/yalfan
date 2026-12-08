using Yalfan.Domain.Common;

namespace Yalfan.Domain.Notifications;

/// <summary>
/// One SMS handed to the provider: to whom, of which kind, when, and whether the provider took
/// it, with its own id for the message so the developer can find it in the provider's panel when
/// a code does not arrive. The text is never kept, because a login code is in it (ADR 0044), the
/// same reason the login codes themselves are kept only as hashes. Whether the message was
/// delivered joins in 10.1.
/// </summary>
public sealed class SentSms : Entity
{
    public const int MaxKindLength = 40;
    public const int MaxProviderLength = 20;
    public const int MaxProviderMessageIdLength = 40;
    public const int MaxFailureLength = 40;

    private SentSms()
    {
    }

    private SentSms(
        MobileNumber mobileNumber,
        string kind,
        string provider,
        DateTimeOffset sentAt,
        SentSmsOutcome outcome,
        string? providerMessageId,
        string? failure)
    {
        MobileNumber = mobileNumber;
        Kind = kind;
        Provider = provider;
        SentAt = sentAt;
        Outcome = outcome;
        ProviderMessageId = providerMessageId;
        Failure = failure;
    }

    /// <summary>The number it was sent to.</summary>
    public MobileNumber MobileNumber { get; private init; } = null!;

    public string Kind { get; private init; } = null!;

    public string Provider { get; private init; } = null!;

    public DateTimeOffset SentAt { get; private init; }

    public SentSmsOutcome Outcome { get; private init; }

    /// <summary>The provider's id for the message, when it took it and gave one.</summary>
    public string? ProviderMessageId { get; private init; }

    /// <summary>Why the provider did not take it: its status code, <c>timeout</c> or <c>network</c>.</summary>
    public string? Failure { get; private init; }

    public static SentSms Accepted(MobileNumber mobileNumber, string kind, string provider, string? providerMessageId, DateTimeOffset sentAt)
    {
        CheckCommon(mobileNumber, kind, provider);
        if (providerMessageId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(providerMessageId);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(providerMessageId.Length, MaxProviderMessageIdLength, nameof(providerMessageId));
        }

        return new SentSms(mobileNumber, kind, provider, sentAt, SentSmsOutcome.Accepted, providerMessageId, null);
    }

    public static SentSms Failed(MobileNumber mobileNumber, string kind, string provider, string failure, DateTimeOffset sentAt)
    {
        CheckCommon(mobileNumber, kind, provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(failure);

        // The reason is a short code from the adapter; a longer one is cut, not refused, so a
        // provider's odd answer can never stop the record of a failed send.
        var reason = failure.Length > MaxFailureLength ? failure[..MaxFailureLength] : failure;
        return new SentSms(mobileNumber, kind, provider, sentAt, SentSmsOutcome.Failed, null, reason);
    }

    private static void CheckCommon(MobileNumber mobileNumber, string kind, string provider)
    {
        ArgumentNullException.ThrowIfNull(mobileNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(kind.Length, MaxKindLength, nameof(kind));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(provider.Length, MaxProviderLength, nameof(provider));
    }
}

public enum SentSmsOutcome
{
    Accepted = 1,
    Failed = 2,
}
