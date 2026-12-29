namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// The host names the words write: on login codes the panel's (<c>Sms:PanelHost</c>, ADR 0044),
/// the app's (<c>Sms:AppHost</c>, ADR 0046) and the store's (<c>Sms:StoreHost</c>, ADR 0099), so each door's code is offered by the phone only on its
/// own site, and under three business messages the site to look at. None while <c>Sms:Links</c> is
/// off (ADR 0044 point 17).
/// </summary>
internal sealed record SmsHosts(string Panel, string App, string Store)
{
    /// <summary>
    /// The hosts set, or <paramref name="fallback"/> for one that is not: the log provider writes
    /// <c>localhost</c> in Development; Kavenegar cannot start without all three (SmsOptionsValidator).
    /// Null while <c>Sms:Links</c> is off: the words then name no site.
    /// </summary>
    public static SmsHosts? From(SmsOptions options, string fallback)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Links ? new SmsHosts(Or(options.PanelHost, fallback), Or(options.AppHost, fallback), Or(options.StoreHost, fallback)) : null;
    }

    private static string Or(string? host, string fallback) => string.IsNullOrWhiteSpace(host) ? fallback : host;
}
