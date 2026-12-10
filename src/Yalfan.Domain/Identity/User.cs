using Yalfan.Domain.Common;

namespace Yalfan.Domain.Identity;

/// <summary>
/// A person who can log in. There is no password: a user proves who he is with a one-time code
/// sent by SMS to one of his <see cref="LoginNumbers"/> (ADR 0012).
/// </summary>
/// <remarks>
/// Owner accounts come from the server's configuration, not from the panel (ADR 0026): their
/// role, active flag and numbers are not changed here, except that a number can be switched off
/// and on, and an account always keeps one number switched on.
/// <para>
/// A contractor's account (<see cref="IsContractorAccount"/>) has no login numbers: he logs in to
/// the app with the mobile on his profile, read there at every login, never copied (ADR 0046).
/// The account keeps his name and active flag in step with the profile, in the same save.
/// </para>
/// </remarks>
public sealed class User : Entity
{
    public const int FullNameMaxLength = 100;

    private readonly List<LoginNumber> _loginNumbers = [];

    private User()
    {
    }

    private User(string fullName, Role role, DateTimeOffset createdAt)
    {
        FullName = fullName;
        Role = role;
        IsActive = true;
        CreatedAt = createdAt;
    }

    public string FullName { get; private set; } = null!;

    public Role Role { get; private set; }

    /// <summary>An inactive user cannot log in or renew a session.</summary>
    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The numbers he logs in with, in no particular order. None for a contractor's account.</summary>
    public IReadOnlyCollection<LoginNumber> LoginNumbers => _loginNumbers.AsReadOnly();

    /// <summary>
    /// The contractor this account belongs to (Parties), for a contractor's account only; one
    /// account per contractor (ADR 0046).
    /// </summary>
    public Guid? ContractorId { get; private set; }

    /// <summary>Set in the server's configuration and locked in the panel (ADR 0026).</summary>
    public bool IsOwnerAccount => Role == Role.Owner;

    /// <summary>
    /// A contractor's login to the app. Changed only from his profile in Parties, never from the
    /// users screen, which does not list it (ADR 0046).
    /// </summary>
    public bool IsContractorAccount => Role == Role.Contractor;

    /// <summary>A staff user: the owner, a manager or an operator, with one number or more.</summary>
    public static Result<User> Create(string? fullName, MobileNumber mobileNumber, Role role, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(mobileNumber);

        // A contractor's account is made with his profile and has no number of its own.
        if (role == Role.Contractor)
        {
            return IdentityErrors.RoleNotAllowed;
        }

        var name = CheckName(fullName);
        if (name.IsFailure)
        {
            return name.Error;
        }

        var user = new User(name.Value, role, createdAt);
        user._loginNumbers.Add(new LoginNumber(mobileNumber));
        return user;
    }

    /// <summary>
    /// The account a new contractor logs in to the app with, made in the same save as his profile.
    /// No number: his profile's mobile is read at every login (ADR 0046).
    /// </summary>
    public static Result<User> CreateForContractor(Guid contractorId, string? fullName, DateTimeOffset createdAt)
    {
        if (contractorId == Guid.Empty)
        {
            throw new ArgumentException("A contractor's account needs the contractor's id.", nameof(contractorId));
        }

        var name = CheckName(fullName);
        if (name.IsFailure)
        {
            return name.Error;
        }

        return new User(name.Value, Role.Contractor, createdAt) { ContractorId = contractorId };
    }

    public bool HasLoginNumber(MobileNumber mobileNumber) =>
        _loginNumbers.Exists(number => number.MobileNumber == mobileNumber);

    public Result Rename(string? fullName)
    {
        var name = CheckName(fullName);
        if (name.IsFailure)
        {
            return name.Error;
        }

        FullName = name.Value;
        return Result.Success();
    }

    /// <summary>
    /// Between manager and operator only: a second owner is decided in the server's
    /// configuration, never in the panel (ADR 0012), an owner account keeps its role, and a
    /// contractor's account is no staff account and never becomes one (ADR 0046).
    /// </summary>
    public Result ChangeRole(Role role)
    {
        if (IsOwnerAccount)
        {
            return IdentityErrors.OwnerLocked;
        }

        if (IsContractorAccount)
        {
            return IdentityErrors.ContractorAccount;
        }

        if (role is Role.Owner or Role.Contractor)
        {
            return IdentityErrors.RoleNotAllowed;
        }

        Role = role;
        return Result.Success();
    }

    /// <summary>
    /// Gives a manager or an operator a new number, for a lost phone. His sessions must end with
    /// it; the handler does that, since sessions are not part of the user.
    /// </summary>
    public Result ChangeMobileNumber(MobileNumber mobileNumber)
    {
        ArgumentNullException.ThrowIfNull(mobileNumber);

        if (IsOwnerAccount)
        {
            return IdentityErrors.OwnerLocked;
        }

        // His number is the mobile on his profile, changed there (ADR 0046).
        if (IsContractorAccount)
        {
            return IdentityErrors.ContractorAccount;
        }

        // A manager or operator has exactly one number: only an owner account gets more.
        _loginNumbers.Single().ChangeTo(mobileNumber);
        return Result.Success();
    }

    /// <summary>
    /// The user can no longer log in or renew a session; his open access token dies within its
    /// ten minutes. The account and its history stay. A contractor's account follows his profile,
    /// switched off and on with it (ADR 0046).
    /// </summary>
    public Result Deactivate()
    {
        if (IsOwnerAccount)
        {
            return IdentityErrors.OwnerLocked;
        }

        IsActive = false;
        return Result.Success();
    }

    public Result Activate()
    {
        if (IsOwnerAccount)
        {
            return IdentityErrors.OwnerLocked;
        }

        IsActive = true;
        return Result.Success();
    }

    /// <summary>
    /// Adds a number to an owner account, from the server's configuration at start. A number it
    /// already has is left as it is, so a restart never switches a number back on.
    /// </summary>
    public Result AddLoginNumber(MobileNumber mobileNumber)
    {
        ArgumentNullException.ThrowIfNull(mobileNumber);

        if (!IsOwnerAccount)
        {
            return IdentityErrors.SingleLoginNumber;
        }

        if (!HasLoginNumber(mobileNumber))
        {
            _loginNumbers.Add(new LoginNumber(mobileNumber));
        }

        return Result.Success();
    }

    /// <summary>
    /// Switches a number off. One number always stays on, so an account can never be locked out
    /// from inside the panel: not by mistake, and not by someone holding a stolen phone (ADR 0026).
    /// </summary>
    public Result DeactivateLoginNumber(Guid loginNumberId)
    {
        var number = _loginNumbers.Find(n => n.Id == loginNumberId);
        if (number is null)
        {
            return IdentityErrors.LoginNumberNotFound;
        }

        if (number.IsActive && _loginNumbers.Count(n => n.IsActive) == 1)
        {
            return IdentityErrors.LastLoginNumber;
        }

        number.Deactivate();
        return Result.Success();
    }

    public Result ActivateLoginNumber(Guid loginNumberId)
    {
        var number = _loginNumbers.Find(n => n.Id == loginNumberId);
        if (number is null)
        {
            return IdentityErrors.LoginNumberNotFound;
        }

        number.Activate();
        return Result.Success();
    }

    private static Result<string> CheckName(string? fullName)
    {
        var name = fullName?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            return IdentityErrors.FullNameRequired;
        }

        if (name.Length > FullNameMaxLength)
        {
            return IdentityErrors.FullNameTooLong;
        }

        return name;
    }
}
