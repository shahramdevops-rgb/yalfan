using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

/// <summary>
/// A place the workshop's own money is kept in, an account at a bank or the cash in the workshop (task 7.1, ADR 0093).
/// What is in it is always added up from its rows (<see cref="MoneyMovement"/>) and is stored nowhere, so nothing can
/// disagree with them.
/// <para>
/// The name is a single Persian column, as a material's is, because only the panel shows it. It is unique, since the
/// person who picks an account knows it by its name alone. No account or card number is asked: nothing here pays, and
/// what is not kept cannot leak.
/// </para>
/// </summary>
public sealed class MoneyAccount : Entity
{
    public const int NameMaxLength = 60;

    private MoneyAccount()
    {
    }

    public string Name { get; private set; } = null!;

    public MoneyAccountKind Kind { get; private set; }

    /// <summary>
    /// The workshop's day the account was added on. Its opening balance is what was in it then, so all that moved before
    /// is in that number already, and no row is of an earlier day. It never changes.
    /// </summary>
    public DateOnly OpenedOn { get; private init; }

    /// <summary>
    /// An inactive account is left out of the pickers for new payments; its rows stay, and one more can still be written,
    /// since what is left in a closed account goes somewhere (ADR 0022).
    /// </summary>
    public bool IsActive { get; private set; }

    public static Result<MoneyAccount> Create(string? name, MoneyAccountKind kind, DateOnly openedOn)
    {
        var account = new MoneyAccount { OpenedOn = openedOn, IsActive = true };
        var described = account.Describe(name, kind);

        return described.IsFailure ? described.Error : account;
    }

    public Result Describe(string? name, MoneyAccountKind kind)
    {
        var normalized = NormalizeName(name);
        if (normalized.Length == 0)
        {
            return MoneyAccountErrors.NameRequired;
        }

        if (normalized.Length > NameMaxLength)
        {
            return MoneyAccountErrors.NameTooLong;
        }

        Name = normalized;
        Kind = kind;
        return Result.Success();
    }

    /// <summary>A name as it is stored and compared, its digits in Persian: «ملت 4521» and «ملت ۴۵۲۱» are one account.</summary>
    public static string NormalizeName(string? name) => Digits.ToPersian(PersianText.Normalize(name));

    /// <summary>
    /// Whether money that moved on <paramref name="day"/> is in the opening balance already, so no row is written of it. Of
    /// the first day itself, a row is taken to have moved after the balance was read.
    /// </summary>
    public bool HadBeforeOpening(DateOnly day) => day < OpenedOn;

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
