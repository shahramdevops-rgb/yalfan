using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>The words of every kind of SMS (ADR 0044): one part each, the opt-out line last.</summary>
public sealed class SmsTextsTests
{
    /// <summary>
    /// The real hosts: the panel's is the longest a login code's last line will name; the app's is
    /// a contractor's (ADR 0046).
    /// </summary>
    private static readonly SmsHosts Hosts = new("panel.yalfan.ir", "app.yalfan.ir");

    /// <summary>Values for each kind; a new kind without them fails the tests below.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Samples = new()
    {
        [SmsKinds.LoginCode] = new() { ["code"] = "999999" },
        [SmsKinds.AppLoginCode] = new() { ["code"] = "999999" },
    };

    public static TheoryData<string> Kinds => [.. SmsKinds.All];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_fits_in_one_sms(string kind)
    {
        var text = SmsTexts.For(Message(kind), Hosts);

        Assert.True(text.Length <= SmsTexts.OnePart, $"{kind} is {text.Length} characters; one SMS holds {SmsTexts.OnePart}.");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_ends_with_the_opt_out_line(string kind)
    {
        Assert.EndsWith("\nلغو11", SmsTexts.For(Message(kind), Hosts), StringComparison.Ordinal);
    }

    [Fact]
    public void The_login_code_appears_once_on_the_line_phones_read_it_from()
    {
        var text = SmsTexts.For(Message(SmsKinds.LoginCode), Hosts);

        Assert.Equal("کد ورود یلفان\nاین کد را به کسی ندهید.\n@panel.yalfan.ir #999999\nلغو11", text);
        Assert.Single(text.Split('\n'), line => line.Contains("999999", StringComparison.Ordinal));
    }

    [Fact]
    public void The_apps_login_code_names_the_apps_host_so_the_phone_offers_it_only_there()
    {
        var text = SmsTexts.For(Message(SmsKinds.AppLoginCode), Hosts);

        Assert.Equal("کد ورود یلفان\nاین کد را به کسی ندهید.\n@app.yalfan.ir #999999\nلغو11", text);
    }

    private static SmsMessage Message(string kind) =>
        new(MobileNumber.Create("09121234567").Value, kind, Samples[kind]);
}
