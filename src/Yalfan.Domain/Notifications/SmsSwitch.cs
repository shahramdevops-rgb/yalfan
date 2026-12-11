namespace Yalfan.Domain.Notifications;

/// <summary>
/// The on/off switch of one group of messages, such as a contractor's money messages (ADR 0055).
/// Only the owner turns it, and each turn is in the audit, so he sees who stopped a group and when.
/// While a group is off, none of its messages is queued; a login code is in no group and is
/// always sent. One row per group, made by the migration that adds the group, so every group
/// starts on.
/// <para>
/// Not an <see cref="Common.Entity"/>: its key is the group's own name, which the code knows, so
/// the audit names the row by that name and no id has to be looked up first.
/// </para>
/// </summary>
public sealed class SmsSwitch
{
    public const int MaxGroupLength = 30;

    private SmsSwitch()
    {
    }

    /// <summary>The group's key, such as <c>contractor_money</c>.</summary>
    public string Group { get; private init; } = null!;

    public bool IsOn { get; private set; }

    /// <summary>
    /// A switch for a group, on. The rows come from the migrations; this makes one only when a
    /// group's row is missing and the owner turns it (ADR 0055 point 5).
    /// </summary>
    public static SmsSwitch For(string group)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(group);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(group.Length, MaxGroupLength, nameof(group));
        return new SmsSwitch { Group = group, IsOn = true };
    }

    /// <summary>Turns the group on or off; turning it to where it already is changes nothing, so the audit records nothing.</summary>
    public void Turn(bool on) => IsOn = on;
}
