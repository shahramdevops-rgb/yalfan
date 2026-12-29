using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Yalfan.Application.Common;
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

    /// <summary>
    /// The workers' and contractors' app's host name (<c>app.yalfan.ir</c>), written on a
    /// contractor's login code the same way (ADR 0046). The log provider uses <c>localhost</c>
    /// when it is not set.
    /// </summary>
    public string? AppHost { get; set; }

    /// <summary>
    /// The store's host name (<c>yalfan.ir</c>), written on a customer's login code the same way (ADR 0099).
    /// The log provider uses <c>localhost</c> when it is not set.
    /// </summary>
    public string? StoreHost { get; set; }

    /// <summary>
    /// Whether the words name the sites (<see cref="PanelHost"/>, <see cref="AppHost"/>, <see cref="StoreHost"/>): the
    /// login code's <c>@host #code</c> line and the site under three business messages. Off by
    /// default, because Kavenegar refuses a message with a link in it (status 420) until the
    /// account is allowed links; the developer asked for that on 1405/09/27 (task 3.0b, ADR 0044
    /// point 17). Turned on in the server's <c>.env</c> (<c>SMS_LINKS=true</c>) once it is, with no
    /// new release. The hosts are still required with Kavenegar, so turning it on needs nothing else.
    /// </summary>
    public bool Links { get; set; }

    /// <summary>
    /// Outside Development and Testing, the log provider is allowed only until this instant, which
    /// must lie at most <see cref="SmsOptionsValidator.LogAtMost"/> ahead when the API starts. Then
    /// the provider writes no more codes, and the API does not start with it again. For the server
    /// before the SMS line is active (ADR 0044 point 16): whoever can read the server's log
    /// already holds the server, and the end date closes the door even if nobody remembers it.
    /// </summary>
    public DateTimeOffset? LogUntil { get; set; }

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
/// outside Development and Testing without an end date at most 30 days ahead, because a login code
/// in a production log lets anyone who reads the log log in; and when Kavenegar lacks its key, the
/// panel's host, the app's or the store's, because then no login code could be sent to that door and nobody
/// could log in there (ADR 0012, ADR 0044, ADR 0046). Kavenegar is allowed in Development too, for
/// the real send from the developer's machine (task 3.0b).
/// </summary>
internal sealed class SmsOptionsValidator(IHostEnvironment environment, IClock clock) : IValidateOptions<SmsOptions>
{
    /// <summary>How far ahead <see cref="SmsOptions.LogUntil"/> may lie when the API starts.</summary>
    public static readonly TimeSpan LogAtMost = TimeSpan.FromDays(30);

    public ValidateOptionsResult Validate(string? name, SmsOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Provider))
        {
            return ValidateOptionsResult.Fail("Sms:Provider is not set. Use \"Log\" in Development.");
        }

        return options.Provider switch
        {
            SmsProviders.Log => ValidateLog(options),
            SmsProviders.Kavenegar => ValidateKavenegar(options),
            _ => ValidateOptionsResult.Fail($"Sms:Provider \"{options.Provider}\" is not known."),
        };
    }

    private ValidateOptionsResult ValidateLog(SmsOptions options)
    {
        if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
        {
            return ValidateOptionsResult.Success;
        }

        var now = clock.UtcNow;
        return options.LogUntil switch
        {
            null => ValidateOptionsResult.Fail(
                "The Log SMS provider writes login codes to the log. Outside Development and Testing it needs "
                + "Sms:LogUntil, a time at most 30 days ahead, until Kavenegar's key is set (ADR 0044)."),
            var until when until <= now => ValidateOptionsResult.Fail(
                $"Sms:LogUntil ({until:O}) has passed, so the Log SMS provider is closed: set Sms:Provider to Kavenegar with its key (ADR 0044)."),
            var until when until > now + LogAtMost => ValidateOptionsResult.Fail(
                $"Sms:LogUntil ({until:O}) is more than 30 days ahead; the Log SMS provider is a stopgap until Kavenegar's key is set (ADR 0044)."),
            _ => ValidateOptionsResult.Success,
        };
    }

    private static ValidateOptionsResult ValidateKavenegar(SmsOptions options)
    {
        var failures = new List<string>();
        var key = options.Kavenegar.ApiKey;
        if (string.IsNullOrWhiteSpace(key) || key.Any(char.IsWhiteSpace))
        {
            failures.Add("Sms:Kavenegar:ApiKey is not set.");
        }

        CheckHost("Sms:PanelHost", "the panel's", "panel.yalfan.ir", options.PanelHost, failures);
        CheckHost("Sms:AppHost", "the app's", "app.yalfan.ir", options.AppHost, failures);
        CheckHost("Sms:StoreHost", "the store's", "yalfan.ir", options.StoreHost, failures);

        var sender = options.Kavenegar.Sender;
        if (!string.IsNullOrEmpty(sender) && !sender.All(char.IsAsciiDigit))
        {
            failures.Add("Sms:Kavenegar:Sender must be the line's number in Latin digits, or empty for the account's default line.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void CheckHost(string setting, string whose, string example, string? host, List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(host) || Uri.CheckHostName(host) != UriHostNameType.Dns)
        {
            failures.Add($"{setting} must be {whose} host name, such as {example}, without a scheme or port.");
        }
        else if (LoginCodeLength(host) > SmsTexts.OnePart)
        {
            // With Sms:Links on, the host is in every login code; a longer one would make each code
            // two paid parts. Checked with it off too, so turning it on can never break the start.
            failures.Add($"{setting} is too long: the login code would not fit in one SMS of {SmsTexts.OnePart} characters.");
        }
    }

    private static int LoginCodeLength(string host) => SmsTexts.For(
        new SmsMessage(MobileNumber.Create("09120000000").Value, SmsKinds.LoginCode, new Dictionary<string, string> { ["code"] = "000000" }),
        new SmsHosts(host, host, host)).Length;
}
