namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// The host names written on login codes: the panel's (<c>Sms:PanelHost</c>, ADR 0044) and the
/// app's (<c>Sms:AppHost</c>, ADR 0046), so each door's code is offered by the phone only on its
/// own site.
/// </summary>
internal sealed record SmsHosts(string Panel, string App)
{
    /// <summary>
    /// The hosts set, or <paramref name="fallback"/> for one that is not: the log provider writes
    /// <c>localhost</c> in Development; Kavenegar cannot start without both (SmsOptionsValidator).
    /// </summary>
    public static SmsHosts From(SmsOptions options, string fallback)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new SmsHosts(Or(options.PanelHost, fallback), Or(options.AppHost, fallback));
    }

    private static string Or(string? host, string fallback) => string.IsNullOrWhiteSpace(host) ? fallback : host;
}
