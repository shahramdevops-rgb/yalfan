using Yalfan.Domain.Common;

namespace Yalfan.Application.Common.Sms;

/// <summary>
/// Sends an SMS through the configured provider. A message is a kind plus values; the provider
/// adapter words it from the application's own text, never from a template registered with the
/// provider, so changing the text needs no one's approval (ADR 0044).
/// </summary>
public interface ISmsSender
{
    /// <summary>
    /// Hands the message to the provider. A refusal, a timeout or an unreachable provider comes
    /// back in the receipt, not as an exception, so the caller always records what happened and
    /// keeps its own answer (ADR 0044). Only a bug throws.
    /// </summary>
    Task<SmsReceipt> SendAsync(SmsMessage message, CancellationToken cancellationToken);
}

public sealed record SmsMessage(MobileNumber To, string Kind, IReadOnlyDictionary<string, string> Values);

/// <summary>
/// What the provider said: accepted, with its own id for the message when it gives one, or
/// failed, with a short reason (the provider's status code, <c>timeout</c>, <c>network</c>).
/// </summary>
public sealed record SmsReceipt(string Provider, string? ProviderMessageId, string? Failure)
{
    public bool IsAccepted => Failure is null;

    public static SmsReceipt Accepted(string provider, string? providerMessageId) => new(provider, providerMessageId, null);

    public static SmsReceipt Failed(string provider, string failure) => new(provider, null, failure);
}

/// <summary>The kinds of message; the provider adapters word each one (ADR 0044).</summary>
public static class SmsKinds
{
    /// <summary>The panel's login code. Value: <c>code</c>. Always sent: it has no on/off switch (ADR 0044).</summary>
    public const string LoginCode = "login_code";

    /// <summary>
    /// The app's login code, for a contractor (ADR 0046). Value: <c>code</c>. The same words, naming
    /// the app's host; a kind of its own, so the record tells the two doors apart. Always sent, like
    /// the panel's.
    /// </summary>
    public const string AppLoginCode = "app_login_code";

    /// <summary>Every kind, so a test can check that each is worded, fits one SMS and ends as the rules require.</summary>
    public static readonly IReadOnlyList<string> All = [LoginCode, AppLoginCode];
}
