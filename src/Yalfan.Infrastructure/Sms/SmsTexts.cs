using System.Globalization;
using Yalfan.Application.Common.Sms;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// The words of every SMS, kept in the application rather than as templates in the provider's
/// panel, so changing them needs no one's approval (ADR 0044). Persian only: messages go to staff
/// and contractors, whose panels are Persian. Every provider adapter words messages here. The
/// business messages are `docs/design/sms.md`'s, approved by the developer on 1405/09/20, with
/// «برگهٔ کار» for a work order and «کم‌پرداخت» for a credit (ADR 0054).
/// </summary>
internal static class SmsTexts
{
    /// <summary>
    /// The opt-out line, which the rules require at the end of every message (the developer,
    /// 1405/09/17: «لغو ۱۱ … واجبه باید در انتهای تمام پیام ها نوشته بشه»). Added here, after every
    /// kind's own words, so no message can leave it out.
    /// </summary>
    public const string OptOut = "لغو11";

    /// <summary>
    /// One SMS holds 70 Persian characters; a longer text goes as parts of 67, each paid for
    /// (Kavenegar's documentation). A login code must fit in one.
    /// </summary>
    public const int OnePart = 70;

    /// <summary>
    /// Two parts of 67: the most a business message may take with its largest numbers. The phone
    /// shows the parts as one message; the developer accepted the cost (1405/09/20, ADR 0054).
    /// </summary>
    public const int TwoParts = 2 * 67;

    /// <summary>
    /// A work order, as the messages name it: «برگه» alone says nothing among his other messages
    /// (the developer, 1405/09/20: «برگه هم بشه برگه کار»).
    /// </summary>
    private const string WorkOrder = "برگهٔ کار";

    /// <summary>A credit (ADR 0041), named by what happened, since «جبران» was not understood.</summary>
    private const string Credit = "کم‌پرداخت";

    /// <summary>The thousands separator the apps write between groups of digits («۱۲٬۵۰۰٬۰۰۰»).</summary>
    private const char ThousandsSeparator = '٬';

    private static readonly string[] JalaliMonths =
    [
        "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
        "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند",
    ];

    private static readonly PersianCalendar Jalali = new();

    public static string For(SmsMessage message, SmsHosts hosts)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(hosts);

        var values = message.Values;
        var words = message.Kind switch
        {
            SmsKinds.LoginCode => LoginCode(values["code"], hosts.Panel),
            SmsKinds.AppLoginCode => LoginCode(values["code"], hosts.App),
            SmsKinds.WorkOrderIssued =>
                $"یلفان: {WorkOrder} {Number(values["number"])} برای شما نوشته شد.\n"
                + $"{Number(values["pieces"])} تکه، برگشت تا {Day(values["dueOn"])}",
            SmsKinds.DeliveryChecked => Check("تحویل", values),
            SmsKinds.CheckCorrected => Check("اصلاح", values),
            SmsKinds.WorkOrderCancelled => $"یلفان: {WorkOrder} {Number(values["number"])} باطل شد.\n{hosts.App}",
            SmsKinds.Payment => $"یلفان: {Rial(values["amount"])} به شبای شما واریز شد.",
            SmsKinds.Advance => $"یلفان: {Rial(values["amount"])} مساعده به شبای شما واریز شد.",
            SmsKinds.Deduction => $"یلفان: {Rial(values["amount"])} از حساب شما کسر شد.\nدلیلش: {hosts.App}",
            SmsKinds.Credit =>
                $"یلفان: {Rial(values["amount"])} {Credit} {WorkOrder} {Number(values["number"])} به حساب شما اضافه شد.",
            SmsKinds.EntryReversed => $"یلفان: {EntryName(values["entry"])} {Rial(values["amount"])} اشتباه بود و پس گرفته شد.",
            SmsKinds.WorkOrderLate =>
                $"یلفان: روز برگشت {WorkOrder} {Number(values["number"])} گذشته است.\n"
                + $"{Number(values["pieces"])} تکه هنوز پیش شماست.",
            SmsKinds.LateSummary => $"یلفان: {Number(values["count"])} {WorkOrder} از روز برگشت گذشته است.\n{hosts.Panel}",
            _ => throw new ArgumentOutOfRangeException(nameof(message), message.Kind, "No words for this kind of SMS."),
        };
        return words + "\n" + OptOut;
    }

    /// <summary>
    /// The code appears only on the last line of its own words, as <c>@host #code</c>, the form
    /// phones read a code from (the developer, 1405/09/17: «کد ورود یلفان … همون پایینیه کافیه»).
    /// The host is the site the code is for: the panel's, or the app's for a contractor (ADR 0046).
    /// </summary>
    private static string LoginCode(string code, string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        return $"کد ورود یلفان\nاین کد را به کسی ندهید.\n@{host} #{code}";
    }

    /// <summary>
    /// A delivery checked, or its check corrected: the counts with a zero left out, then the pay,
    /// left out too when it is zero (nothing came back good). A correction with no count at all
    /// only took the check back (it was typed on the wrong work order), and says so (decided on
    /// 10.5's plan, 1405/09/21), so the message he kept no longer says pieces the work order does
    /// not have; a check always has a count.
    /// </summary>
    private static string Check(string what, IReadOnlyDictionary<string, string> values)
    {
        var counts = new[] { (values["accepted"], "سالم"), (values["rework"], "تعمیر"), (values["rejected"], "خراب") }
            .Where(count => long.Parse(count.Item1, CultureInfo.InvariantCulture) > 0)
            .Select(count => $"{Number(count.Item1)} {count.Item2}")
            .ToList();
        var said = counts.Count > 0 ? string.Join("، ", counts) : "تحویل قبلی اشتباه بود و پس گرفته شد.";
        var lines = new List<string> { $"یلفان، {what} {WorkOrder} {Number(values["number"])}:", said };
        if (long.Parse(values["pay"], CultureInfo.InvariantCulture) > 0)
        {
            lines.Add($"مزد {Rial(values["pay"])}");
        }

        return string.Join("\n", lines.Where(line => line.Length > 0));
    }

    /// <summary>The entry taken back, as the message's first word names it.</summary>
    private static string EntryName(string entry) => entry switch
    {
        SmsKinds.Payment => "واریز",
        SmsKinds.Advance => "مساعدهٔ",
        SmsKinds.Deduction => "کسر",
        SmsKinds.Credit => Credit,
        _ => throw new ArgumentOutOfRangeException(nameof(entry), entry, "Not an entry a message can name as taken back."),
    };

    /// <summary>
    /// An amount: its Rial figure only, with no Toman words under it, an exception to ADR 0002
    /// point 9 for the length (the developer, 1405/09/20; `docs/design/sms.md`).
    /// </summary>
    private static string Rial(string amount)
    {
        var grouped = long.Parse(amount, CultureInfo.InvariantCulture).ToString("#,0", CultureInfo.InvariantCulture);
        return Persian(grouped.Replace(',', ThousandsSeparator)) + " ریال";
    }

    private static string Number(string value) => Persian(long.Parse(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));

    /// <summary>A calendar day as people say it, the Jalali day and month without the year: «۲۵ آذر».</summary>
    private static string Day(string value)
    {
        var day = DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToDateTime(TimeOnly.MinValue);
        return $"{Persian(Jalali.GetDayOfMonth(day).ToString(CultureInfo.InvariantCulture))} {JalaliMonths[Jalali.GetMonth(day) - 1]}";
    }

    private static string Persian(string latin) => string.Create(latin.Length, latin, static (span, source) =>
    {
        for (var i = 0; i < source.Length; i++)
        {
            span[i] = char.IsAsciiDigit(source[i]) ? (char)('۰' + (source[i] - '0')) : source[i];
        }
    });
}
