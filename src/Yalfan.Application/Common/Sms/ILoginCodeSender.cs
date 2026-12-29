namespace Yalfan.Application.Common.Sms;

/// <summary>
/// Hands a login code to the background sender and returns at once, so a person asking for a
/// code gets the answer before the provider is reached: a staff number's answer then takes as long
/// as a stranger's, and a slow provider holds no request (ADR 0054, closing ADR 0044 point 10's
/// gap). The code is kept only in memory until it is sent, never in the database; if the API
/// stops in that moment the code is lost and the person asks again after the wait.
/// </summary>
public interface ILoginCodeSender
{
    /// <summary>Sends this login code soon, for this user, or for nobody known yet at the store (ADR 0099), and records the send.</summary>
    void Send(SmsMessage loginCode, Guid? userId);

    /// <summary>
    /// Completes when every code handed over so far has been sent and recorded: the Development
    /// login page waits on it before it shows the code (ADR 0012), and so do the tests.
    /// </summary>
    Task WhenIdleAsync(CancellationToken cancellationToken);
}

/// <summary>A login code waiting in memory: the message, the user it is for, if one, and when it was asked for.</summary>
public sealed record LoginCodeToSend(SmsMessage Message, Guid? UserId, DateTimeOffset AskedAt);
