using Yalfan.Domain.Common;

namespace Yalfan.Domain.Identity;

public static class IdentityErrors
{
    /// <summary>The code is wrong: the number has a code still usable, and this is not it.</summary>
    public static readonly Error OtpInvalid = Error.Unauthenticated("identity.otp_invalid");

    /// <summary>
    /// No usable code: expired, already used, too many wrong tries, never sent, or the number has
    /// no account at this door; the last two look the same, so a try cannot test numbers (ADR 0046).
    /// </summary>
    public static readonly Error OtpExpired = Error.Unauthenticated("identity.otp_expired");

    /// <summary>
    /// No more codes to this number for now, or from the store at all (ADR 0099). Said only at the store: there every
    /// number gets a code, so it tells nothing of who has an account, and a buyer must not wait for an SMS that is not sent.
    /// </summary>
    public static readonly Error CodesExhausted = Error.Rule("identity.codes_exhausted");

    /// <summary>The session cannot be renewed; the user must log in again.</summary>
    public static readonly Error RefreshInvalid = Error.Unauthenticated("identity.refresh_invalid");

    /// <summary>
    /// Another tab renewed the session a moment ago. Not a theft: the frontend retries once with
    /// the new cookie.
    /// </summary>
    public static readonly Error RefreshSuperseded = Error.Unauthenticated("identity.refresh_superseded");

    public static readonly Error MobileTaken = Error.Conflict("identity.mobile_taken");

    public static readonly Error UserNotFound = Error.NotFound("identity.user_not_found");

    public static readonly Error FullNameRequired = Error.Validation("identity.full_name_required");

    public static readonly Error FullNameTooLong = Error.Validation("identity.full_name_too_long");

    /// <summary>The panel gives a user only the manager or operator role (ADR 0012).</summary>
    public static readonly Error RoleNotAllowed = Error.Validation("identity.role_not_allowed");

    public static readonly Error LoginNumberNotFound = Error.NotFound("identity.login_number_not_found");

    /// <summary>
    /// An owner account's role, active flag and numbers come from the server's configuration, not
    /// from the panel (ADR 0026).
    /// </summary>
    public static readonly Error OwnerLocked = Error.Rule("identity.owner_locked");

    /// <summary>An account keeps at least one number switched on, so it can always log in (ADR 0026).</summary>
    public static readonly Error LastLoginNumber = Error.Rule("identity.last_login_number");

    /// <summary>
    /// A number of one's own account is switched back on by another owner account, never by the
    /// account itself: a thief whose page on the stolen phone still works for a few minutes must
    /// not switch the stolen number back on (ADR 0026).
    /// </summary>
    public static readonly Error OwnNumberSwitchOn = Error.Rule("identity.own_number_switch_on");

    /// <summary>Only an owner account has more than one number; a manager's or operator's is changed instead.</summary>
    public static readonly Error SingleLoginNumber = Error.Rule("identity.single_login_number");

    /// <summary>
    /// A contractor's account follows his profile: its name, number and active flag are changed on
    /// the contractor, never as a user (ADR 0046).
    /// </summary>
    public static readonly Error ContractorAccount = Error.Rule("identity.contractor_account");

    /// <summary>
    /// An app request whose token no longer stands for an active contractor: he was switched off
    /// after the token was issued, which lives ten minutes (ADR 0047). A login that no longer
    /// counts, so the app does what it does for any 401: it renews, which his ended sessions
    /// refuse, and shows the login.
    /// </summary>
    public static readonly Error ContractorInactive = Error.Unauthenticated("identity.contractor_inactive");

    /// <summary>A customer's login at the store that is over, was ended, or never was (ADR 0099).</summary>
    public static readonly Error CustomerSessionOver = Error.Unauthenticated("identity.customer_session_over");
}
