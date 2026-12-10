using Yalfan.Application.Common.Sms;

namespace Yalfan.Application.Identity.Sessions;

/// <summary>
/// Where a person logs in. The two doors never open for each other's people (ADR 0046): one
/// number may be a staff user's and a contractor's at once (ADR 0020), so each door looks only at
/// its own accounts for it, and each gets its own codes, sessions and SMS. The door comes from the
/// route the request reached, never from the request's body.
/// </summary>
public enum LoginDoor
{
    /// <summary>The panel (<c>/panel/auth</c>, panel.yalfan.ir): the owner, the manager, the operator.</summary>
    Panel,

    /// <summary>
    /// The workers' and contractors' app (<c>/app/auth</c>, app.yalfan.ir): contractors now,
    /// in-house workers with 10.6.
    /// </summary>
    App,
}

/// <summary>What each door's login sends.</summary>
public static class LoginDoors
{
    /// <summary>
    /// The kind of SMS that carries the door's login code: each names its own site, so the phone
    /// offers the code only there (ADR 0044, ADR 0046), and the record tells the doors apart. Read
    /// by the login and by the Development page that shows the code (ADR 0049).
    /// </summary>
    public static string LoginCodeKind(this LoginDoor door) => door == LoginDoor.App ? SmsKinds.AppLoginCode : SmsKinds.LoginCode;
}
