using Yalfan.Domain.Common;

namespace Yalfan.Application.Common.Sms;

/// <summary>
/// The messages the log provider kept instead of sending them. The Development panel reads the
/// login code from here and shows it on its login page (ADR 0012). Only the log provider keeps
/// messages; with a real provider the outbox is always empty (ADR 0044).
/// </summary>
public interface ISmsOutbox
{
    /// <summary>The last message kept for this number of this kind, or null when there is none.</summary>
    KeptSms? Last(MobileNumber to, string kind);
}

/// <summary>A message the stand-in provider kept, and when it would have been sent.</summary>
public sealed record KeptSms(SmsMessage Message, DateTimeOffset SentAt);
