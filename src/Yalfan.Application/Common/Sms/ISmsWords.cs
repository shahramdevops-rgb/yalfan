using Yalfan.Domain.Common;

namespace Yalfan.Application.Common.Sms;

/// <summary>
/// A queued message's words as the phone shows them, worded again from its kind and values for
/// the owner's list (ADR 0055), by the same words the provider adapters send (ADR 0044), so the
/// list and the phone never say two things. The text itself is never stored (ADR 0054), so a
/// message whose words have changed since it was sent reads in today's words.
/// </summary>
public interface ISmsWords
{
    /// <summary>The words, or null when its values cannot be worded (a message given up as <c>error</c>).</summary>
    string? Of(MobileNumber to, string kind, IReadOnlyDictionary<string, string> values);
}
