namespace Yalfan.Application.Common.Sms;

/// <summary>
/// The groups of messages the owner turns on and off, one switch per group and never one per
/// message, so the list stays a few lines long as kinds are added (the developer, 1405/09/20:
/// «نمیخام یه لیست خیلی بلند از پیامک رو داشته باشم که مدیر گیج بشه»; `docs/design/sms.md`,
/// ADR 0055). Every business message is in exactly one group; a login code is in none and is
/// always sent, since without it nobody logs in. A new message joins a group; a new group comes
/// only with a new kind of reader (in-house workers, the store's customers), with a migration that
/// adds its switch, on.
/// </summary>
public static class SmsGroups
{
    /// <summary>«کار پیمانکار»: a contractor's work orders and their checks.</summary>
    public const string ContractorWork = "contractor_work";

    /// <summary>«پول پیمانکار»: the money in and out of a contractor's account.</summary>
    public const string ContractorMoney = "contractor_money";

    /// <summary>«دیرکرد»: a late work order to its contractor, and the day's summary to the manager.</summary>
    public const string Late = "late";

    /// <summary>Every group in the order the owner's page lists them, each with its messages.</summary>
    public static readonly IReadOnlyList<SmsGroup> All =
    [
        new(ContractorWork, [SmsKinds.WorkOrderIssued, SmsKinds.DeliveryChecked, SmsKinds.CheckCorrected, SmsKinds.WorkOrderCancelled]),
        new(ContractorMoney, [SmsKinds.Payment, SmsKinds.Advance, SmsKinds.Deduction, SmsKinds.Credit, SmsKinds.EntryReversed]),
        new(Late, [SmsKinds.WorkOrderLate, SmsKinds.LateSummary]),
    ];

    /// <summary>The group a kind of message is in; null for a login code, which is in none.</summary>
    public static string? Of(string kind) => All.FirstOrDefault(group => group.Kinds.Contains(kind))?.Key;

    /// <summary>The group with this key, or null.</summary>
    public static SmsGroup? Find(string? key) => All.FirstOrDefault(group => group.Key == key);
}

/// <summary>One group of messages: its key and the kinds it holds.</summary>
public sealed record SmsGroup(string Key, IReadOnlyList<string> Kinds);
