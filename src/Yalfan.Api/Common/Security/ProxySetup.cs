using IPNetwork = System.Net.IPNetwork;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace Yalfan.Api.Common.Security;

/// <summary>Where the reverse proxy in front of the API connects from (<c>Proxy</c>; ADR 0008).</summary>
public sealed class ProxyOptions
{
    public const string SectionName = "Proxy";

    /// <summary>
    /// Networks in CIDR form, such as <c>172.29.88.0/24</c>: the compose network between Caddy
    /// and the API. Only a request from one of them may say who the client is
    /// (<c>X-Forwarded-For</c>) and that it came over HTTPS (<c>X-Forwarded-Proto</c>).
    /// </summary>
    public string[] KnownNetworks { get; set; } = [];

    /// <summary>The networks named, without the blank entries docker compose passes for an empty variable.</summary>
    internal IReadOnlyList<string> Named => [.. KnownNetworks.Where(network => !string.IsNullOrWhiteSpace(network))];
}

/// <summary>
/// The API behind the reverse proxy (ADR 0008): it believes the proxy about the client's IP and
/// scheme, and only the proxy, and it answers only for the two sites' domains, the panel's and the
/// app's (ADR 0052).
/// </summary>
public static class ProxySetup
{
    public static IServiceCollection AddReverseProxy(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ProxyOptions>()
            .Bind(configuration.GetSection(ProxyOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<ProxyOptions>, ProxyOptionsValidator>();

        // Until the API trusts the proxy's X-Forwarded-For, every request seems to come from the
        // proxy, so the login limit per IP would block everyone at once and the IP in the log
        // would be useless. The proxy is the only hop, and it replaces whatever X-Forwarded-For a
        // client sent, so a client cannot choose the IP it is limited by.
        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ProxyOptions>>((forwarded, proxy) =>
            {
                forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                forwarded.ForwardLimit = 1;

                // The defaults trust the loopback address; nothing but the named networks is trusted.
                forwarded.KnownProxies.Clear();
                forwarded.KnownIPNetworks.Clear();
                foreach (var network in proxy.Value.Named)
                {
                    forwarded.KnownIPNetworks.Add(IPNetwork.Parse(network));
                }
            });

        // AllowedHosts itself is read by ASP.NET Core; this only refuses "*" where it matters.
        services.AddOptions<HostFilteringOptions>().ValidateOnStart();
        services.AddSingleton<IValidateOptions<HostFilteringOptions>, AllowedHostsValidator>();

        return services;
    }
}

/// <summary>
/// Every network must be valid CIDR, and outside Development and Testing there must be one: an
/// API that trusts no proxy sees every client with the proxy's IP (ADR 0008).
/// </summary>
internal sealed class ProxyOptionsValidator(IHostEnvironment environment) : IValidateOptions<ProxyOptions>
{
    public ValidateOptionsResult Validate(string? name, ProxyOptions options)
    {
        var invalid = options.Named.Where(network => !IPNetwork.TryParse(network, out _)).ToList();
        if (invalid.Count > 0)
        {
            return ValidateOptionsResult.Fail($"Proxy:KnownNetworks has values that are not CIDR networks: {string.Join(", ", invalid)}.");
        }

        if (options.Named.Count == 0 && !environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
        {
            return ValidateOptionsResult.Fail(
                "Proxy:KnownNetworks is empty. Outside Development and Testing the API runs behind the reverse proxy; name the network it connects from.");
        }

        return ValidateOptionsResult.Success;
    }
}

/// <summary>
/// Outside Development and Testing, <c>AllowedHosts</c> must name the real domains instead of
/// <c>*</c>, so a request with a forged <c>Host</c> header is refused (ADR 0008).
/// </summary>
internal sealed class AllowedHostsValidator(IHostEnvironment environment) : IValidateOptions<HostFilteringOptions>
{
    public ValidateOptionsResult Validate(string? name, HostFilteringOptions options) =>
        !environment.IsDevelopment() && !environment.IsEnvironment("Testing")
            && (options.AllowedHosts.Count == 0 || options.AllowedHosts.Contains("*"))
            ? ValidateOptionsResult.Fail("AllowedHosts is \"*\". Outside Development and Testing set it to the domains of the panel and the app, apart by a semicolon.")
            : ValidateOptionsResult.Success;
}
