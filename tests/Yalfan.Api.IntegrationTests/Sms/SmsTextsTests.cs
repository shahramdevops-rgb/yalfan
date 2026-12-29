using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>
/// The words of every kind of SMS (ADR 0044, ADR 0054; `docs/design/sms.md`): a login code in one
/// part, a business message in two at most with its largest numbers, the opt-out line last, and
/// each message exactly as the developer approved it, with the sites named (<c>Sms:Links</c> on);
/// with it off, no site named (ADR 0044 point 17).
/// </summary>
public sealed class SmsTextsTests
{
    /// <summary>
    /// The real hosts: the panel's is the longest a login code's last line will name; the app's is
    /// a contractor's (ADR 0046), the store's a customer's (ADR 0099).
    /// </summary>
    private static readonly SmsHosts Hosts = new("panel.yalfan.ir", "app.yalfan.ir", "yalfan.ir");

    /// <summary>The largest values each kind can carry; a new kind without them fails the tests below.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Largest = new()
    {
        [SmsKinds.LoginCode] = new() { ["code"] = "999999" },
        [SmsKinds.AppLoginCode] = new() { ["code"] = "999999" },
        [SmsKinds.StoreLoginCode] = new() { ["code"] = "999999" },
        [SmsKinds.WorkOrderIssued] = new() { ["number"] = "999999", ["pieces"] = "99999", ["dueOn"] = "2027-05-14" },
        [SmsKinds.DeliveryChecked] = Check("999999", "9999", "9999", "9999", "99999999999"),
        [SmsKinds.CheckCorrected] = Check("999999", "9999", "9999", "9999", "99999999999"),
        [SmsKinds.WorkOrderCancelled] = new() { ["number"] = "999999" },
        [SmsKinds.Payment] = new() { ["amount"] = "99999999999" },
        [SmsKinds.Advance] = new() { ["amount"] = "99999999999" },
        [SmsKinds.Deduction] = new() { ["amount"] = "99999999999" },
        [SmsKinds.Credit] = new() { ["amount"] = "99999999999", ["number"] = "999999" },
        [SmsKinds.EntryReversed] = new() { ["entry"] = SmsKinds.Credit, ["amount"] = "99999999999" },
        [SmsKinds.WorkOrderLate] = new() { ["number"] = "999999", ["pieces"] = "99999" },
        [SmsKinds.LateSummary] = new() { ["count"] = "999" },
    };

    public static TheoryData<string> Kinds => [.. SmsKinds.All];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_login_code_fits_in_one_sms_and_a_business_message_in_two(string kind)
    {
        var text = Text(kind, Largest[kind]);
        var limit = SmsKinds.IsLoginCode(kind) ? SmsTexts.OnePart : SmsTexts.TwoParts;

        Assert.True(text.Length <= limit, $"{kind} is {text.Length} characters; it may take {limit}.");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_starts_with_the_workshops_name_or_the_code_and_ends_with_the_opt_out_line(string kind)
    {
        var text = Text(kind, Largest[kind]);

        Assert.StartsWith(SmsKinds.IsLoginCode(kind) ? "کد ورود یلفان" : "یلفان", text, StringComparison.Ordinal);
        Assert.EndsWith("\nلغو11", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_login_code_appears_once_on_the_line_phones_read_it_from()
    {
        var text = Text(SmsKinds.LoginCode, Largest[SmsKinds.LoginCode]);

        Assert.Equal("کد ورود یلفان\nاین کد را به کسی ندهید.\n@panel.yalfan.ir #999999\nلغو11", text);
        Assert.Single(text.Split('\n'), line => line.Contains("999999", StringComparison.Ordinal));
    }

    [Fact]
    public void The_apps_login_code_names_the_apps_host_so_the_phone_offers_it_only_there()
    {
        var text = Text(SmsKinds.AppLoginCode, Largest[SmsKinds.AppLoginCode]);

        Assert.Equal("کد ورود یلفان\nاین کد را به کسی ندهید.\n@app.yalfan.ir #999999\nلغو11", text);
    }

    [Fact]
    public void The_stores_login_code_names_the_stores_host()
    {
        var text = Text(SmsKinds.StoreLoginCode, Largest[SmsKinds.StoreLoginCode]);

        Assert.Equal("کد ورود یلفان\nاین کد را به کسی ندهید.\n@yalfan.ir #999999\nلغو11", text);
    }

    /// <summary>The design page's examples, word for word, with «برگهٔ کار» and «کم‌پرداخت» (1405/09/20).</summary>
    public static TheoryData<string, Dictionary<string, string>, string> Approved => new()
    {
        {
            SmsKinds.WorkOrderIssued, new() { ["number"] = "123", ["pieces"] = "60", ["dueOn"] = "2026-12-16" },
            "یلفان: برگهٔ کار ۱۲۳ برای شما نوشته شد.\n۶۰ تکه، برگشت تا ۲۵ آذر\nلغو11"
        },
        {
            SmsKinds.DeliveryChecked, Check("123", "38", "2", "0", "17100000"),
            "یلفان، تحویل برگهٔ کار ۱۲۳:\n۳۸ سالم، ۲ تعمیر\nمزد ۱۷٬۱۰۰٬۰۰۰ ریال\nلغو11"
        },
        {
            SmsKinds.CheckCorrected, Check("123", "37", "3", "0", "16650000"),
            "یلفان، اصلاح برگهٔ کار ۱۲۳:\n۳۷ سالم، ۳ تعمیر\nمزد ۱۶٬۶۵۰٬۰۰۰ ریال\nلغو11"
        },
        {
            SmsKinds.WorkOrderCancelled, new() { ["number"] = "123" },
            "یلفان: برگهٔ کار ۱۲۳ باطل شد.\napp.yalfan.ir\nلغو11"
        },
        {
            SmsKinds.Payment, new() { ["amount"] = "18000000" },
            "یلفان: ۱۸٬۰۰۰٬۰۰۰ ریال به شبای شما واریز شد.\nلغو11"
        },
        {
            SmsKinds.Advance, new() { ["amount"] = "5000000" },
            "یلفان: ۵٬۰۰۰٬۰۰۰ ریال مساعده به شبای شما واریز شد.\nلغو11"
        },
        {
            SmsKinds.Deduction, new() { ["amount"] = "500000" },
            "یلفان: ۵۰۰٬۰۰۰ ریال از حساب شما کسر شد.\nدلیلش: app.yalfan.ir\nلغو11"
        },
        {
            SmsKinds.Credit, new() { ["amount"] = "450000", ["number"] = "123" },
            "یلفان: ۴۵۰٬۰۰۰ ریال کم‌پرداخت برگهٔ کار ۱۲۳ به حساب شما اضافه شد.\nلغو11"
        },
        {
            SmsKinds.EntryReversed, new() { ["entry"] = SmsKinds.Payment, ["amount"] = "18000000" },
            "یلفان: واریز ۱۸٬۰۰۰٬۰۰۰ ریال اشتباه بود و پس گرفته شد.\nلغو11"
        },
        {
            SmsKinds.WorkOrderLate, new() { ["number"] = "123", ["pieces"] = "20" },
            "یلفان: روز برگشت برگهٔ کار ۱۲۳ گذشته است.\n۲۰ تکه هنوز پیش شماست.\nلغو11"
        },
        {
            SmsKinds.LateSummary, new() { ["count"] = "3" },
            "یلفان: ۳ برگهٔ کار از روز برگشت گذشته است.\npanel.yalfan.ir\nلغو11"
        },
    };

    [Theory]
    [MemberData(nameof(Approved))]
    public void Each_message_says_what_the_developer_approved(string kind, Dictionary<string, string> values, string expected)
    {
        Assert.Equal(expected, Text(kind, values));
    }

    [Theory]
    [InlineData(SmsKinds.Payment, "واریز")]
    [InlineData(SmsKinds.Advance, "مساعدهٔ")]
    [InlineData(SmsKinds.Deduction, "کسر")]
    [InlineData(SmsKinds.Credit, "کم‌پرداخت")]
    public void An_entry_taken_back_is_named_by_its_kind(string entry, string word)
    {
        var text = Text(SmsKinds.EntryReversed, new() { ["entry"] = entry, ["amount"] = "500000" });

        Assert.StartsWith($"یلفان: {word} ۵۰۰٬۰۰۰ ریال اشتباه بود", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_count_of_zero_is_left_out_and_so_is_a_pay_of_zero()
    {
        var text = Text(SmsKinds.DeliveryChecked, Check("7", "0", "0", "4", "0"));

        Assert.Equal("یلفان، تحویل برگهٔ کار ۷:\n۴ خراب\nلغو11", text);
    }

    [Fact]
    public void A_check_corrected_to_nothing_says_it_was_taken_back()
    {
        // Typed on the wrong work order and taken back with no right counts (decided on 10.5's
        // plan). One SMS up to work order 999; past it two parts, as five other messages take with
        // «برگهٔ کار» (ADR 0054 point 14).
        var text = Text(SmsKinds.CheckCorrected, Check("123", "0", "0", "0", "0"));
        var largest = Text(SmsKinds.CheckCorrected, Check("999999", "0", "0", "0", "0"));

        Assert.Equal("یلفان، اصلاح برگهٔ کار ۱۲۳:\nتحویل قبلی اشتباه بود و پس گرفته شد.\nلغو11", text);
        Assert.True(text.Length <= SmsTexts.OnePart, $"{text.Length} characters");
        Assert.True(largest.Length <= SmsTexts.TwoParts, $"{largest.Length} characters");
    }

    [Theory]
    [InlineData("2026-03-21", "۱ فروردین")]
    [InlineData("2026-05-10", "۲۰ اردیبهشت")]
    [InlineData("2027-03-20", "۲۹ اسفند")]
    public void A_return_day_is_the_jalali_day_and_month(string dueOn, string said)
    {
        var text = Text(SmsKinds.WorkOrderIssued, new() { ["number"] = "1", ["pieces"] = "1", ["dueOn"] = dueOn });

        Assert.Contains($"برگشت تا {said}\n", text, StringComparison.Ordinal);
    }

    private static Dictionary<string, string> Check(string number, string accepted, string rework, string rejected, string pay) => new()
    {
        ["number"] = number,
        ["accepted"] = accepted,
        ["rework"] = rework,
        ["rejected"] = rejected,
        ["pay"] = pay,
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void With_links_off_no_message_names_a_site_and_each_still_ends_with_the_opt_out_line(string kind)
    {
        // Kavenegar refuses a message with a link until the account is allowed one (status 420,
        // ADR 0044 point 17).
        var text = Text(kind, Largest[kind], hosts: null);

        Assert.DoesNotContain("yalfan.ir", text, StringComparison.Ordinal);
        Assert.DoesNotContain("@", text, StringComparison.Ordinal);
        Assert.EndsWith("\nلغو11", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SmsKinds.LoginCode)]
    [InlineData(SmsKinds.AppLoginCode)]
    [InlineData(SmsKinds.StoreLoginCode)]
    public void With_links_off_the_code_is_its_last_line_alone(string kind)
    {
        Assert.Equal("کد ورود یلفان\nاین کد را به کسی ندهید.\n999999\nلغو11", Text(kind, Largest[kind], hosts: null));
    }

    /// <summary>The three messages that end with a site, as they go while links are off.</summary>
    public static TheoryData<string, Dictionary<string, string>, string> WithoutLinks => new()
    {
        { SmsKinds.WorkOrderCancelled, new() { ["number"] = "123" }, "یلفان: برگهٔ کار ۱۲۳ باطل شد.\nلغو11" },
        { SmsKinds.Deduction, new() { ["amount"] = "500000" }, "یلفان: ۵۰۰٬۰۰۰ ریال از حساب شما کسر شد.\nلغو11" },
        { SmsKinds.LateSummary, new() { ["count"] = "3" }, "یلفان: ۳ برگهٔ کار از روز برگشت گذشته است.\nلغو11" },
    };

    [Theory]
    [MemberData(nameof(WithoutLinks))]
    public void With_links_off_a_message_that_ends_with_a_site_leaves_that_line_out(string kind, Dictionary<string, string> values, string expected)
    {
        Assert.Equal(expected, Text(kind, values, hosts: null));
    }

    private static string Text(string kind, Dictionary<string, string> values) => Text(kind, values, Hosts);

    private static string Text(string kind, Dictionary<string, string> values, SmsHosts? hosts) =>
        SmsTexts.For(new SmsMessage(MobileNumber.Create("09121234567").Value, kind, values), hosts);
}
