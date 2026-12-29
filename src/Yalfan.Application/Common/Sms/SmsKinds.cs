namespace Yalfan.Application.Common.Sms;

/// <summary>
/// The kinds of message and the values each is worded from; the provider adapters word each one
/// (ADR 0044). The words are `docs/design/sms.md`'s, approved by the developer on 1405/09/20. A
/// value is written as the API would send it: Latin digits, a Rial amount as a whole number, a
/// day as <c>yyyy-MM-dd</c>; the words put it into Persian.
/// </summary>
public static class SmsKinds
{
    /// <summary>The panel's login code. Value: <c>code</c>. Always sent: it has no on/off switch (ADR 0044).</summary>
    public const string LoginCode = "login_code";

    /// <summary>
    /// The app's login code, for a contractor (ADR 0046). Value: <c>code</c>. The same words, naming
    /// the app's host; a kind of its own, so the record tells the two doors apart. Always sent, like
    /// the panel's.
    /// </summary>
    public const string AppLoginCode = "app_login_code";

    /// <summary>
    /// The store's login code, for a customer (ADR 0099). Value: <c>code</c>. The same words, naming the store's host. Always
    /// sent, like the others, within the store's own limits.
    /// </summary>
    public const string StoreLoginCode = "store_login_code";

    /// <summary>A work order issued to him. Values: <c>number</c>, <c>pieces</c>, <c>dueOn</c>.</summary>
    public const string WorkOrderIssued = "work_order_issued";

    /// <summary>
    /// A delivery checked (ADR 0035). Values: <c>number</c>, <c>accepted</c>, <c>rework</c>,
    /// <c>rejected</c>, <c>pay</c> (the check's pay line, ADR 0038).
    /// </summary>
    public const string DeliveryChecked = "delivery_checked";

    /// <summary>A check corrected: the right counts and their pay. The same values as <see cref="DeliveryChecked"/>.</summary>
    public const string CheckCorrected = "check_corrected";

    /// <summary>A work order cancelled (ADR 0036). Value: <c>number</c>.</summary>
    public const string WorkOrderCancelled = "work_order_cancelled";

    /// <summary>A payment to his IBAN (ADR 0039). Value: <c>amount</c>.</summary>
    public const string Payment = "payment";

    /// <summary>An advance to his IBAN (ADR 0039). Value: <c>amount</c>.</summary>
    public const string Advance = "advance";

    /// <summary>A deduction from his account (ADR 0039); its reason is in the app. Value: <c>amount</c>.</summary>
    public const string Deduction = "deduction";

    /// <summary>A credit, «کم‌پرداخت», for a work order that paid him too little (ADR 0041). Values: <c>amount</c>, <c>number</c>.</summary>
    public const string Credit = "credit";

    /// <summary>
    /// An entry typed by mistake and taken back (ADR 0039, ADR 0041). Values: <c>entry</c> (one of
    /// <see cref="ReversedEntries"/>), <c>amount</c>.
    /// </summary>
    public const string EntryReversed = "entry_reversed";

    /// <summary>A work order past its return day with pieces still with him (ADR 0042). Values: <c>number</c>, <c>pieces</c>.</summary>
    public const string WorkOrderLate = "work_order_late";

    /// <summary>The day's late work orders, to the workshop manager. Value: <c>count</c>.</summary>
    public const string LateSummary = "late_summary";

    /// <summary>The entries an <see cref="EntryReversed"/> message can name, as its <c>entry</c> value.</summary>
    public static readonly IReadOnlyList<string> ReversedEntries = [Payment, Advance, Deduction, Credit];

    /// <summary>Every kind, so a test can check that each is worded, fits its length and ends as the rules require.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        LoginCode, AppLoginCode, StoreLoginCode,
        WorkOrderIssued, DeliveryChecked, CheckCorrected, WorkOrderCancelled,
        Payment, Advance, Deduction, Credit, EntryReversed,
        WorkOrderLate, LateSummary,
    ];

    /// <summary>
    /// A login code is never stored and never queued with the business messages: its code would
    /// be in the row (ADR 0044, ADR 0054).
    /// </summary>
    public static bool IsLoginCode(string kind) => kind is LoginCode or AppLoginCode or StoreLoginCode;
}
