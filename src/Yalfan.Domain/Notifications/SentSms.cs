using Yalfan.Domain.Common;

namespace Yalfan.Domain.Notifications;

/// <summary>
/// One SMS: a business message queued in the same save as the change it reports and sent after
/// it, or a login code recorded once it was sent (ADR 0054). Either way the row says to whom, of
/// which kind, when, whether the provider took it, with its own id for the message, and later
/// whether it reached the phone. The text is never kept, because a login code is in it (ADR 0044);
/// a queued message keeps the values it is worded from, and a login code keeps none, so its code
/// is never stored, the same reason the login codes themselves are kept only as hashes.
/// </summary>
public sealed class SentSms : Entity
{
    public const int MaxKindLength = 40;
    public const int MaxProviderLength = 20;
    public const int MaxProviderMessageIdLength = 40;
    public const int MaxFailureLength = 40;
    public const int MaxDeliveryCodeLength = 10;

    /// <summary>
    /// How long a queued message is tried: a notice a day late is still true, and past a day the
    /// office has seen the failure in the list (10.1b) and told him itself.
    /// </summary>
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromHours(24);

    /// <summary>
    /// How long the provider keeps a message's status (Kavenegar: 48 hours); past it nothing more
    /// can be learned, so a message still on its way is recorded as unknown.
    /// </summary>
    public static readonly TimeSpan DeliveryKnownFor = TimeSpan.FromHours(48);

    /// <summary>How often a message on its way is asked about: Kavenegar asks the operator every 5 minutes.</summary>
    public static readonly TimeSpan DeliveryCheckEvery = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The waits after each failed try: 1, 5 and 30 minutes, then an hour each. A provider that is
    /// down for a moment is tried again soon; one that is down for hours is not asked every minute.
    /// </summary>
    private static readonly TimeSpan[] Waits =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(30),
        TimeSpan.FromHours(1),
    ];

    private SentSms()
    {
    }

    private SentSms(MobileNumber mobileNumber, string kind, DateTimeOffset queuedAt)
    {
        ArgumentNullException.ThrowIfNull(mobileNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(kind.Length, MaxKindLength, nameof(kind));

        MobileNumber = mobileNumber;
        Kind = kind;
        QueuedAt = queuedAt;
    }

    /// <summary>The number it was sent to.</summary>
    public MobileNumber MobileNumber { get; private init; } = null!;

    public string Kind { get; private init; } = null!;

    /// <summary>
    /// What a queued message is worded from (a work order's number, an amount), kept so it is sent
    /// as it was true at its event. Null for a login code, whose value is the code.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Values { get; private init; }

    /// <summary>
    /// Our own id for a queued message, sent with it so the provider never sends it twice when it
    /// is tried again after an answer that did not come back (Kavenegar's <c>localid</c>).
    /// </summary>
    public long? LocalId { get; private init; }

    /// <summary>When it was queued, or for a login code when it was asked for.</summary>
    public DateTimeOffset QueuedAt { get; private init; }

    public SentSmsOutcome Outcome { get; private set; }

    /// <summary>How many times it was handed to the provider.</summary>
    public int Attempts { get; private set; }

    /// <summary>When a queued message is tried next; null once it is sent or given up.</summary>
    public DateTimeOffset? NextAttemptAt { get; private set; }

    /// <summary>The provider that last answered; null while a queued message has not been tried.</summary>
    public string? Provider { get; private set; }

    /// <summary>When the provider took it, or when it was given up.</summary>
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>The provider's id for the message, when it took it and gave one.</summary>
    public string? ProviderMessageId { get; private set; }

    /// <summary>
    /// Why the provider did not take it: its status code, <c>timeout</c> or <c>network</c>. While a
    /// queued message waits for its next try, the last try's reason.
    /// </summary>
    public string? Failure { get; private set; }

    /// <summary>Whether it reached the phone, once the provider was asked; null before.</summary>
    public SmsDelivery? Delivery { get; private set; }

    /// <summary>The provider's own status code for the delivery, to look up in its documentation.</summary>
    public string? DeliveryCode { get; private set; }

    /// <summary>When the provider was last asked about it, answered or not.</summary>
    public DateTimeOffset? DeliveryCheckedAt { get; private set; }

    /// <summary>Whether the provider may still tell where it is: taken, and no final answer yet.</summary>
    public bool IsOnItsWay => Outcome == SentSmsOutcome.Accepted && Delivery is null or SmsDelivery.Pending;

    /// <summary>A business message, queued to be sent after the save that holds it (ADR 0054).</summary>
    public static SentSms Queue(
        MobileNumber mobileNumber,
        string kind,
        IReadOnlyDictionary<string, string> values,
        long localId,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(localId);

        return new SentSms(mobileNumber, kind, now)
        {
            Values = new Dictionary<string, string>(values),
            LocalId = localId,
            Outcome = SentSmsOutcome.Queued,
            NextAttemptAt = now,
        };
    }

    /// <summary>A login code the provider took. Its code is in no column (ADR 0044).</summary>
    public static SentSms Accepted(
        MobileNumber mobileNumber,
        string kind,
        string provider,
        string? providerMessageId,
        DateTimeOffset askedAt,
        DateTimeOffset sentAt)
    {
        var sms = new SentSms(mobileNumber, kind, askedAt);
        sms.Accept(provider, providerMessageId, sentAt);
        return sms;
    }

    /// <summary>A login code the provider did not take. It is not tried again: a code lives two minutes.</summary>
    public static SentSms Failed(
        MobileNumber mobileNumber,
        string kind,
        string provider,
        string failure,
        DateTimeOffset askedAt,
        DateTimeOffset sentAt)
    {
        var sms = new SentSms(mobileNumber, kind, askedAt) { Attempts = 1 };
        sms.GiveUp(CheckedProvider(provider), failure, sentAt);
        return sms;
    }

    /// <summary>The provider took a queued message.</summary>
    public void RecordAccepted(string provider, string? providerMessageId, DateTimeOffset now)
    {
        RequireQueued();
        Accept(provider, providerMessageId, now);
    }

    /// <summary>
    /// The provider did not take a queued message. A failure of the message itself (a number or a
    /// text the provider refuses) is final; any other is tried again after the next wait, until
    /// <see cref="GiveUpAfter"/> has passed since it was queued.
    /// </summary>
    public void RecordFailure(string provider, string failure, bool final, DateTimeOffset now)
    {
        RequireQueued();
        ArgumentException.ThrowIfNullOrWhiteSpace(failure);

        Attempts++;
        var next = now + Waits[Math.Min(Attempts, Waits.Length) - 1];
        if (final || next >= QueuedAt + GiveUpAfter)
        {
            GiveUp(CheckedProvider(provider), failure, now);
            return;
        }

        Provider = CheckedProvider(provider);
        Failure = Cut(failure);
        NextAttemptAt = next;
    }

    /// <summary>
    /// Gives up a queued message that waited past <see cref="GiveUpAfter"/> without being tried
    /// in time (the API was stopped): sent a day late, it would no longer be news. Returns whether
    /// it was given up.
    /// </summary>
    public bool GiveUpIfTooOld(DateTimeOffset now)
    {
        RequireQueued();
        if (now < QueuedAt + GiveUpAfter)
        {
            return false;
        }

        GiveUp(Provider, Failure ?? "expired", now);
        return true;
    }

    /// <summary>What the provider said about where a message it took is now.</summary>
    public void RecordDelivery(SmsDelivery delivery, string code, DateTimeOffset now)
    {
        if (Outcome != SentSmsOutcome.Accepted)
        {
            throw new InvalidOperationException("Only a message the provider took has a delivery.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Delivery = delivery;
        DeliveryCode = code.Length > MaxDeliveryCodeLength ? code[..MaxDeliveryCodeLength] : code;
        DeliveryCheckedAt = now;
    }

    /// <summary>The provider was asked and said nothing about it: asked again after <see cref="DeliveryCheckEvery"/>.</summary>
    public void RecordAskedWithoutAnswer(DateTimeOffset now)
    {
        if (!IsOnItsWay)
        {
            throw new InvalidOperationException("Only a message on its way is asked about.");
        }

        DeliveryCheckedAt = now;
    }

    /// <summary>
    /// A message still on its way when the provider no longer keeps its status: recorded as
    /// unknown, so it is not asked about again. Returns whether it was.
    /// </summary>
    public bool GiveUpDeliveryIfTooOld(DateTimeOffset now)
    {
        if (!IsOnItsWay || now < SentAt!.Value + DeliveryKnownFor)
        {
            return false;
        }

        Delivery = SmsDelivery.Unknown;
        DeliveryCheckedAt = now;
        return true;
    }

    private void Accept(string provider, string? providerMessageId, DateTimeOffset now)
    {
        if (providerMessageId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(providerMessageId);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(providerMessageId.Length, MaxProviderMessageIdLength, nameof(providerMessageId));
        }

        Provider = CheckedProvider(provider);
        Attempts++;
        Outcome = SentSmsOutcome.Accepted;
        ProviderMessageId = providerMessageId;
        Failure = null;
        NextAttemptAt = null;
        SentAt = now;
    }

    private void GiveUp(string? provider, string failure, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(failure);

        Provider = provider;
        Outcome = SentSmsOutcome.Failed;
        Failure = Cut(failure);
        NextAttemptAt = null;
        SentAt = now;
    }

    private void RequireQueued()
    {
        if (Outcome != SentSmsOutcome.Queued)
        {
            throw new InvalidOperationException("Only a queued message is sent or given up.");
        }
    }

    private static string CheckedProvider(string provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(provider.Length, MaxProviderLength, nameof(provider));
        return provider;
    }

    // The reason is a short code from the adapter; a longer one is cut, not refused, so a
    // provider's odd answer can never stop the record of a failed send.
    private static string Cut(string failure) => failure.Length > MaxFailureLength ? failure[..MaxFailureLength] : failure;
}

public enum SentSmsOutcome
{
    /// <summary>Waiting to be sent, or to be tried again.</summary>
    Queued = 3,

    Accepted = 1,

    /// <summary>Not sent: the provider refused it, or it was given up.</summary>
    Failed = 2,
}

/// <summary>Whether a message the provider took reached the phone (ADR 0054).</summary>
public enum SmsDelivery
{
    /// <summary>With the provider or the operator, not delivered yet.</summary>
    Pending = 1,

    Delivered = 2,

    /// <summary>The operator could not deliver it, or the phone's owner blocked the line.</summary>
    NotDelivered = 3,

    /// <summary>The provider no longer knows, or never knew, the message.</summary>
    Unknown = 4,
}
