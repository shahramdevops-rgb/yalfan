using Yalfan.Domain.Common;

namespace Yalfan.Domain.Notifications;

public static class NotificationErrors
{
    /// <summary>No group of messages has this key (ADR 0055).</summary>
    public static readonly Error SmsGroupNotFound = Error.NotFound("sms.group_not_found");
}
