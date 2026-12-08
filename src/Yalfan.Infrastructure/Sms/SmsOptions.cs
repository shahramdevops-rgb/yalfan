using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;

namespace Yalfan.Infrastructure.Sms;

/// <summary>Which SMS provider sends messages (<c>Sms:Provider</c>), and its settings. The provider has no default.</summary>
public sealed class SmsOptions
{
    public const string SectionName = "Sms";

    public string? Provider { get; set; }

    /// <summary>
    /// The panel's host name, without a scheme or port (<c>panel.yalfan.ir</c>), written on the
    /// login code's last line so the phone offers the code only on that site (ADR 0044). The log
    /// provider uses <c>localhost</c> when it is not set.
    /// </summary>
    public string? PanelHost { get; set; }

    public KavenegarOptions Kavenegar { get; set; } = new();
}

/// <summary><c>Sms:Kavenegar</c>. The key comes from user-secrets or the server's <c>.env</c>, never the repository.</summary>
public sealed class KavenegarOptions
{
    public string? ApiKey { get; set; }

    /// <summary>The service line's number; empty sends from the account's default line.</summary>
    public string? Sender { get; set; }
}

public static class SmsProviders
{
    /// <summary>Sends nothing and writes the message, login code included, to the log.</summary>
    public const string Log = "Log";

    /// <summary>Kavenegar's REST API (ADR 0044).</summary>
    public const string Kavenegar = "Kavenegar";
}

/// <summary>
/// Stops the start when no provider is set or it is not known; when the log provider is chosen
/// outside Development and Testing, because a login code in a production log lets anyone who
/// reads the log log in; and when Kavenegar lacks its key or the panel's host, because then no
/// login code could be sent and nobody could log in (ADR 0012, ADR 0044). Kavenegar is allowed in
/// Development too, for the real send from the developer's machine (task 3.0b).
/// </summary>
internal sealed class SmsOptionsValidator(IHostEnvironment environment) : IValidateOptions<SmsOptions>
{
    public ValidateOptionsResult Validate(string? name, SmsOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Provider))
        {
            return ValidateOptionsResult.Fail("Sms:Provider is not set. Use \"Log\" in Development.");
        }

        return options.Provider switch
        {
            SmsProviders.Log => ValidateLog(),
            SmsProviders.Kavenegar => ValidateKavenegar(options),
            _ => ValidateOptionsResult.Fail($"Sms:Provider \"{options.Provider}\" is not known."),
        };
    }

    private ValidateOptionsResult ValidateLog() =>
        environment.IsDevelopment() || environment.IsEnvironment("Testing")
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                "The Log SMS provider writes login codes to the log; it is allowed only in Development and Testing.");

    private static ValidateOptionsResult ValidateKavenegar(SmsOptions options)
    {
        var failures = new List<string>();
        var key = options.Kavenegar.ApiKey;
        if (string.IsNullOrWhiteSpace(key) || key.Any(char.IsWhiteSpace))
        {
            failures.Add("Sms:Kavenegar:ApiKey is not set.");
        }

        if (string.IsNullOrWhiteSpace(options.PanelHost) || Uri.CheckHostName(options.PanelHost) != UriHostNameType.Dns)
        {
            failures.Add("Sms:PanelHost must be the panel's host name, such as panel.yalfan.ir, without a scheme or port.");
        }
        else if (LoginCodeLength(options.PanelHost) > SmsTexts.OnePart)
        {
            // The host is in every login code; a longer one would make each code two paid parts.
            failures.Add($"Sms:PanelHost is too long: the login code would not fit in one SMS of {SmsTexts.OnePart} characters.");
        }

        var sender = options.Kavenegar.Sender;
        if (!string.IsNullOrEmpty(sender) && !sender.All(char.IsAsciiDigit))
        {
            failures.Add("Sms:Kavenegar:Sender must be the line's number in Latin digits, or empty for the account's default line.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static int LoginCodeLength(string panelHost) => SmsTexts.For(
        new SmsMessage(MobileNumber.Create("09120000000").Value, SmsKinds.LoginCode, new Dictionary<string, string> { ["code"] = "000000" }),
        panelHost).Length;
}
