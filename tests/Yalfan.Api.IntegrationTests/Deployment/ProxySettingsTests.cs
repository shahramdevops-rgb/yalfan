using System.Net;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Yalfan.Api.Common.Security;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests.Deployment;

/// <summary>
/// Behind the reverse proxy (ADR 0008) the API answers only for the two sites' domains, the panel's
/// and the app's (ADR 0052), and for <c>api</c>, its name where the store's server reads it (ADR
/// 0062); outside Development and Testing it does not start without the proxy's network and the real
/// domains.
/// </summary>
public sealed class ProxySettingsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string PanelDomain = "panel.yalfan.ir";
    private const string AppDomain = "app.yalfan.ir";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_request_for_another_host_is_refused()
    {
        // As deploy/compose.yml passes it: both sites' hosts and the API's name on the store's
        // network, in one setting, apart by semicolons. The store's own host is not among them: the
        // proxy forwards nothing there to the API.
        using var api = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("AllowedHosts", $"{PanelDomain};{AppDomain};api"));
        using var client = api.CreateClient();

        var forged = await client.GetAsync("/health", Cancel);
        var answered = new Dictionary<string, HttpStatusCode>();
        foreach (var host in new[] { PanelDomain, AppDomain, "api:8080", "yalfan.ir" })
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/health");
            request.Headers.Host = host;
            answered[host] = (await client.SendAsync(request, Cancel)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Equal(HttpStatusCode.OK, answered[PanelDomain]);
        Assert.Equal(HttpStatusCode.OK, answered[AppDomain]);
        // With its port, as the store's server sends it (http://api:8080).
        Assert.Equal(HttpStatusCode.OK, answered["api:8080"]);
        Assert.Equal(HttpStatusCode.BadRequest, answered["yalfan.ir"]);
    }

    [Theory]
    [InlineData(PanelDomain, "172.29.88.0/24", true)]
    [InlineData("*", "172.29.88.0/24", false)]
    [InlineData(PanelDomain, "", false)]
    public async Task In_production_the_api_starts_only_with_the_domain_and_the_proxy_network(
        string allowedHosts, string proxyNetwork, bool starts)
    {
        using var production = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("AllowedHosts", allowedHosts);
            builder.UseSetting("Proxy:KnownNetworks:0", proxyNetwork);
            // The log SMS provider stops the start outside Development and Testing (ADR 0012);
            // lifted here only, as this test is about the proxy's settings.
            builder.ConfigureTestServices(services => services.RemoveAll<IValidateOptions<SmsOptions>>());
        });

        if (starts)
        {
            using var client = production.CreateClient();
            var request = new HttpRequestMessage(HttpMethod.Get, "/health");
            request.Headers.Host = PanelDomain;
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(request, Cancel)).StatusCode);
        }
        else
        {
            Assert.ThrowsAny<Exception>(() => production.CreateClient());
        }
    }

    [Theory]
    [InlineData("Production", false)]
    [InlineData("Staging", false)]
    [InlineData("Production", true)]
    public void No_proxy_network_is_refused_outside_development_and_testing(string environment, bool blankEntry)
    {
        // A blank entry is what docker compose passes when the variable in .env is empty.
        using var services = Proxy(environment, blankEntry ? new() { ["Proxy:KnownNetworks:0"] = " " } : []);

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<ProxyOptions>>().Value);
        Assert.Contains("Proxy:KnownNetworks is empty", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void No_proxy_network_is_allowed_in_development_and_testing(string environment)
    {
        using var services = Proxy(environment, []);

        Assert.Empty(services.GetRequiredService<IOptions<ProxyOptions>>().Value.KnownNetworks);
    }

    [Theory]
    [InlineData("172.29.88.0/33")]
    [InlineData("caddy")]
    [InlineData("172.29.88.1")]
    public void A_proxy_network_that_is_not_cidr_is_refused(string network)
    {
        using var services = Proxy("Production", new() { ["Proxy:KnownNetworks:0"] = network });

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<ProxyOptions>>().Value);
        Assert.Contains(network, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_cidr_proxy_network_is_accepted()
    {
        using var services = Proxy("Production", new() { ["Proxy:KnownNetworks:0"] = "172.29.88.0/24" });

        Assert.Equal(["172.29.88.0/24"], services.GetRequiredService<IOptions<ProxyOptions>>().Value.KnownNetworks);
    }

    [Theory]
    [InlineData("Production", "*", false)]
    [InlineData("Staging", "*", false)]
    [InlineData("Production", PanelDomain, true)]
    [InlineData("Development", "*", true)]
    [InlineData("Testing", "*", true)]
    public void Any_host_is_refused_outside_development_and_testing(string environment, string allowedHost, bool accepted)
    {
        using var services = Proxy(environment, []);
        var validator = services.GetServices<IValidateOptions<HostFilteringOptions>>().Single();

        var result = validator.Validate(Options.DefaultName, new HostFilteringOptions { AllowedHosts = [allowedHost] });

        Assert.Equal(accepted, result.Succeeded);
    }

    private static ServiceProvider Proxy(string environment, Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = environment });
        services.AddReverseProxy(configuration);
        return services.BuildServiceProvider();
    }
}
