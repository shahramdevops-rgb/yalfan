using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Infrastructure;

namespace Yalfan.Api.IntegrationTests.Auth;

/// <summary>
/// One client IP may ask for five login codes and try ten in ten minutes (ADR 0008). The client's
/// IP is taken from X-Forwarded-For only when the request comes from the proxy's network. Each
/// test starts its own API, so its limits start empty; each request uses a new number, so the
/// limits per number (ADR 0012) never get in the way.
/// </summary>
public sealed class LoginRateLimitTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string ProxyNetwork = "10.10.0.0/24";
    private static readonly IPAddress Proxy = IPAddress.Parse("10.10.0.5");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_sixth_code_request_from_one_ip_is_refused_with_a_coded_429()
    {
        using var api = Api(Proxy);
        using var client = api.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await RequestCode(client, "203.0.113.10")).StatusCode);
        }

        var refused = await RequestCode(client, "203.0.113.10");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("request.too_many", (await refused.Content.ReadFromJsonAsync<ProblemBody>(Json.Options, Cancel))!.Code);
        // The whole window: a sliding window cannot tell when its next permit frees.
        Assert.Equal(TimeSpan.FromMinutes(10), refused.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task Another_ip_is_not_held_back()
    {
        using var api = Api(Proxy);
        using var client = api.CreateClient();
        for (var i = 0; i < 6; i++)
        {
            await RequestCode(client, "203.0.113.20");
        }

        Assert.Equal(HttpStatusCode.OK, (await RequestCode(client, "203.0.113.21")).StatusCode);
    }

    [Fact]
    public async Task An_eleventh_login_try_from_one_ip_is_refused()
    {
        using var api = Api(Proxy);
        using var client = api.CreateClient();

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await TryCode(client, "203.0.113.30")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await TryCode(client, "203.0.113.30")).StatusCode);
    }

    [Fact]
    public async Task The_two_limits_are_counted_apart()
    {
        using var api = Api(Proxy);
        using var client = api.CreateClient();
        for (var i = 0; i < 6; i++)
        {
            await RequestCode(client, "203.0.113.40");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await TryCode(client, "203.0.113.40")).StatusCode);
    }

    [Fact]
    public async Task The_apps_door_has_the_same_limits_counted_apart_from_the_panels()
    {
        // ADR 0046: a flood at one door never keeps the other door's people out.
        using var api = Api(Proxy);
        using var client = api.CreateClient();
        for (var i = 0; i < 6; i++)
        {
            await RequestCode(client, "203.0.113.70");
        }

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await RequestAppCode(client, "203.0.113.70")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await RequestAppCode(client, "203.0.113.70")).StatusCode);

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await TryAppCode(client, "203.0.113.71")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await TryAppCode(client, "203.0.113.71")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await TryCode(client, "203.0.113.71")).StatusCode);
    }

    [Fact]
    public async Task Addresses_in_one_ipv6_network_share_a_limit()
    {
        // One IPv6 connection usually holds a whole /64 and could take a new address each time.
        using var api = Api(Proxy);
        using var client = api.CreateClient();
        for (var i = 1; i <= 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await RequestCode(client, $"2001:db8:5:6::{i}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await RequestCode(client, "2001:db8:5:6::99")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RequestCode(client, "2001:db8:5:7::1")).StatusCode);
    }

    [Fact]
    public async Task A_client_outside_the_proxy_network_cannot_choose_its_ip()
    {
        // X-Forwarded-For from anyone but the proxy is ignored, so a new value each time does not
        // give a new limit.
        using var api = Api(IPAddress.Parse("198.51.100.7"));
        using var client = api.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await RequestCode(client, $"203.0.113.{50 + i}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await RequestCode(client, "203.0.113.99")).StatusCode);
    }

    [Fact]
    public async Task The_session_routes_are_not_limited()
    {
        // Every open tab renews itself every few minutes from the office's one IP.
        using var api = Api(Proxy);
        using var client = api.CreateClient();

        for (var i = 0; i < 15; i++)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/panel/auth/refresh");
            request.Headers.Add("X-Forwarded-For", "203.0.113.60");
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request, Cancel)).StatusCode);
        }
    }

    /// <summary>The API with the production limits, every request arriving from this address.</summary>
    private WebApplicationFactory<Program> Api(IPAddress from) => factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("LoginRateLimits:CodesPerWindow", "5");
        builder.UseSetting("LoginRateLimits:LoginsPerWindow", "10");
        builder.UseSetting("Proxy:KnownNetworks:0", ProxyNetwork);
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new ArrivingFrom(from)));
    });

    private static Task<HttpResponseMessage> RequestCode(HttpClient client, string clientIp) =>
        Send(client, "/panel/auth/otp", new { mobileNumber = ApiFactory.NextMobile() }, clientIp);

    private static Task<HttpResponseMessage> TryCode(HttpClient client, string clientIp) =>
        Send(client, "/panel/auth/login", new { mobileNumber = ApiFactory.NextMobile(), code = "123456" }, clientIp);

    private static Task<HttpResponseMessage> RequestAppCode(HttpClient client, string clientIp) =>
        Send(client, "/app/auth/otp", new { mobileNumber = ApiFactory.NextMobile() }, clientIp);

    private static Task<HttpResponseMessage> TryAppCode(HttpClient client, string clientIp) =>
        Send(client, "/app/auth/login", new { mobileNumber = ApiFactory.NextMobile(), code = "123456" }, clientIp);

    private static Task<HttpResponseMessage> Send(HttpClient client, string path, object body, string clientIp)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-Forwarded-For", clientIp);
        return client.SendAsync(request, Cancel);
    }

    private sealed record ProblemBody(string Code);

    /// <summary>The test server gives a request no address; this one gives it the proxy's, or another.</summary>
    private sealed class ArrivingFrom(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = address;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
