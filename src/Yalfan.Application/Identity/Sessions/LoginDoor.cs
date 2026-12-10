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
