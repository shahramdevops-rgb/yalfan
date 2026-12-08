using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>The words of every kind of SMS (ADR 0044): one part each, the opt-out line last.</summary>
public sealed class SmsTextsTests
{
    /// <summary>The panel's real host: the longest the login code's last line will name.</summary>
    private const string PanelHost = "panel.yalfan.ir";

    /// <summary>Values for each kind; a new kind without them fails the tests below.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Samples = new()
    {
        [SmsKinds.LoginCode] = new() { ["code"] = "999999" },
    };

    public static TheoryData<string> Kinds => [.. SmsKinds.All];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_fits_in_one_sms(string kind)
    {
        var text = SmsTexts.For(Message(kind), PanelHost);

        Assert.True(text.Length <= SmsTexts.OnePart, $"{kind} is {text.Length} characters; one SMS holds {SmsTexts.OnePart}.");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_ends_with_the_opt_out_line(string kind)
    {
        Assert.EndsWith("\nلغو11", SmsTexts.For(Message(kind), PanelHost), StringComparison.Ordinal);
    }

    [Fact]
    public void The_login_code_appears_once_on_the_line_phones_read_it_from()
    {
        var text = SmsTexts.For(Message(SmsKinds.LoginCode), PanelHost);

        Assert.Equal("کد ورود یلفان\nاین کد را به کسی ندهید.\n@panel.yalfan.ir #999999\nلغو11", text);
        Assert.Single(text.Split('\n'), line => line.Contains("999999", StringComparison.Ordinal));
    }

    private static SmsMessage Message(string kind) =>
        new(MobileNumber.Create("09121234567").Value, kind, Samples[kind]);
}
