using Yalfan.Application.Common.Sms;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// The words of every SMS, kept in the application rather than as templates in the provider's
/// panel, so changing them needs no one's approval (ADR 0044). Persian only: messages go to staff
/// and contractors, whose panels are Persian. Every provider adapter words messages here.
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
    /// (Kavenegar's documentation). Every message must fit in one.
    /// </summary>
    public const int OnePart = 70;

    public static string For(SmsMessage message, SmsHosts hosts)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(hosts);

        var words = message.Kind switch
        {
            SmsKinds.LoginCode => LoginCode(message.Values["code"], hosts.Panel),
            SmsKinds.AppLoginCode => LoginCode(message.Values["code"], hosts.App),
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
}
