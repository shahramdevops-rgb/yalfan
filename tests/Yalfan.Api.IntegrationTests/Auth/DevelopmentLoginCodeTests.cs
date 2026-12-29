using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Sms;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Auth;

/// <summary>
/// Until the SMS provider is connected, the Development login page of each door shows the login
/// code the log provider kept (ADR 0012, ADR 0049), only its own door's. The route must exist in
/// Development only.
/// </summary>
public sealed class DevelopmentLoginCodeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Route = "/panel/auth/dev/otp";
    private const string AppRoute = "/app/auth/dev/otp";
    private const string StoreRoute = "/customer/auth/dev/otp";

    [Fact]
    public async Task Development_shows_the_code_just_sent_and_the_code_logs_in()
    {
        await using var development = InDevelopment();
        using var client = BrowserClient(development);
        var mobile = await factory.CreateUserAsync(Role.Operator);

        Assert.Equal(HttpStatusCode.OK, (await client.RequestCode(mobile)).StatusCode);
        var shown = await client.PostAsJsonAsync(Route, new { mobileNumber = mobile }, Cancel);

        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        var code = (await shown.Body()).GetProperty("code").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await client.Login(mobile, code)).StatusCode);
    }

    [Fact]
    public async Task Development_shows_nothing_for_a_number_that_got_no_code_or_once_the_code_expired()
    {
        await using var development = InDevelopment();
        using var client = BrowserClient(development);
        var mobile = await factory.CreateUserAsync(Role.Operator);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(Route, new { mobileNumber = mobile }, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(Route, new { mobileNumber = "x" }, Cancel)).StatusCode);

        await client.RequestCode(mobile);
        await SentAsync(development);
        factory.Time.Advance(OtpCode.Lifetime);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(Route, new { mobileNumber = mobile }, Cancel)).StatusCode);
    }

    [Fact]
    public async Task The_apps_page_shows_the_apps_code_and_the_code_logs_in_at_the_app()
    {
        await using var development = InDevelopment();
        using var client = BrowserClient(development);
        var mobile = await NewContractorAsync();

        Assert.Equal(HttpStatusCode.OK, (await client.RequestAppCode(mobile)).StatusCode);
        var shown = await client.PostAsJsonAsync(AppRoute, new { mobileNumber = mobile }, Cancel);

        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        var code = (await shown.Body()).GetProperty("code").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await client.AppLogin(mobile, code)).StatusCode);
    }

    [Fact]
    public async Task Each_doors_page_shows_only_its_own_doors_code()
    {
        await using var development = InDevelopment();
        using var client = BrowserClient(development);
        // One number, a manager's and a contractor's at once (ADR 0020), each door with its own code.
        var mobile = await factory.CreateUserAsync(Role.Manager);
        await NewContractorAsync(mobile);

        await client.RequestAppCode(mobile);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(Route, new { mobileNumber = mobile }, Cancel)).StatusCode);

        await client.RequestCode(mobile);
        var panelCode = (await (await client.PostAsJsonAsync(Route, new { mobileNumber = mobile }, Cancel)).Body()).GetProperty("code").GetString();
        var appCode = (await (await client.PostAsJsonAsync(AppRoute, new { mobileNumber = mobile }, Cancel)).Body()).GetProperty("code").GetString();

        Assert.NotNull(panelCode);
        Assert.NotNull(appCode);
        Assert.Equal(HttpStatusCode.OK, (await client.AppLogin(mobile, appCode)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.Login(mobile, panelCode)).StatusCode);
    }

    [Fact]
    public async Task The_apps_page_shows_nothing_for_a_staff_number_or_once_the_code_expired()
    {
        await using var development = InDevelopment();
        using var client = BrowserClient(development);
        var staff = await factory.CreateUserAsync(Role.Operator);
        var contractor = await NewContractorAsync();

        await client.RequestCode(staff);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(AppRoute, new { mobileNumber = staff }, Cancel)).StatusCode);

        await client.RequestAppCode(contractor);
        await SentAsync(development);
        factory.Time.Advance(OtpCode.Lifetime);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(AppRoute, new { mobileNumber = contractor }, Cancel)).StatusCode);
    }

    [Fact]
    public async Task The_stores_page_shows_the_stores_code_alone()
    {
        await using var development = InDevelopment();
        using var client = BrowserClient(development);
        var mobile = await factory.CreateUserAsync(Role.Operator);

        await client.RequestCode(mobile);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(StoreRoute, new { mobileNumber = mobile }, Cancel)).StatusCode);

        await client.PostAsJsonAsync("/customer/auth/otp", new { mobileNumber = mobile }, Cancel);
        var shown = await client.PostAsJsonAsync(StoreRoute, new { mobileNumber = mobile }, Cancel);

        var code = (await shown.Body()).GetProperty("code").GetString()!;
        var login = await client.PostAsJsonAsync("/customer/auth/login", new { mobileNumber = mobile, code }, Cancel);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Theory]
    [InlineData("panel")]
    [InlineData("app")]
    [InlineData("store")]
    public async Task The_route_stays_out_of_the_documents(string document)
    {
        // Only Development maps the route, so only its documents can show it (ApiDocumentTests runs in Testing).
        await using var development = InDevelopment();
        using var client = BrowserClient(development);

        var paths = JsonNode.Parse(await client.GetStringAsync($"/openapi/{document}.json", Cancel))!["paths"]!.AsObject();

        Assert.Contains(paths, path => path.Key.EndsWith("/auth/otp", StringComparison.Ordinal));
        Assert.DoesNotContain(paths, path => path.Key.Contains("/dev/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_route_does_not_exist_outside_development()
    {
        using var anonymous = factory.CreateBrowserClient();
        var mobile = await factory.CreateUserAsync(Role.Operator);
        await anonymous.RequestCode(mobile);

        // An address that does not exist is refused to an anonymous caller like any other, so
        // only a signed-in caller can tell that it is missing.
        var refused = await anonymous.PostAsJsonAsync(Route, new { mobileNumber = mobile }, Cancel);
        using var owner = await factory.CreateClientAsAsync(Role.Owner);
        var missing = await owner.PostAsJsonAsync(Route, new { mobileNumber = mobile }, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task The_stores_route_does_not_exist_outside_development()
    {
        // As at the other doors, an anonymous caller is refused like at any address; and no route is mapped.
        using var anonymous = factory.CreateBrowserClient();
        var refused = await anonymous.PostAsJsonAsync(StoreRoute, new { mobileNumber = ApiFactory.NextMobile() }, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.DoesNotContain(
            factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>(),
            route => route.RoutePattern.RawText!.Contains("/dev/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_apps_route_does_not_exist_outside_development()
    {
        using var anonymous = factory.CreateBrowserClient();
        var mobile = await NewContractorAsync();
        await anonymous.RequestAppCode(mobile);

        // As at the panel: refused to an anonymous caller like any address, missing for a signed-in one.
        var refused = await anonymous.PostAsJsonAsync(AppRoute, new { mobileNumber = mobile }, Cancel);
        using var signedIn = factory.CreateBrowserClient();
        var session = await factory.AppLoginAsync(signedIn, mobile);
        using var request = new HttpRequestMessage(HttpMethod.Post, AppRoute)
        {
            Content = JsonContent.Create(new { mobileNumber = mobile }),
        };
        request.Headers.Authorization = new("Bearer", (await session.Body()).GetProperty("accessToken").GetString());
        var missing = await signedIn.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    /// <summary>Adds a contractor through the panel, as the office does; returns his mobile.</summary>
    private async Task<string> NewContractorAsync(string? mobile = null)
    {
        mobile ??= ApiFactory.NextMobile();
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        await office.CreateContractorAsync(null, mobile);
        return mobile;
    }

    /// <summary>
    /// The same API in Development, with the real log provider, whose outbox the route reads,
    /// instead of the test's capturing sender. The database and the IBAN key are pinned again,
    /// because Development also reads the developer's user-secrets, which name his own database.
    /// </summary>
    private WebApplicationFactory<Program> InDevelopment() => factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Database"] = factory.ConnectionString,
                ["Encryption:IbanKey"] = ApiFactory.IbanKey,
            }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender>(provider => provider.GetRequiredService<LoggingSmsSender>());
        });
    });

    /// <summary>
    /// Waits until the codes asked for are sent: the code is sent a moment after the answer (ADR
    /// 0054), and the clock must move past its lifetime only once it is kept.
    /// </summary>
    private static Task SentAsync(WebApplicationFactory<Program> api) =>
        api.Services.GetRequiredService<ILoginCodeSender>().WhenIdleAsync(Cancel);

    private static HttpClient BrowserClient(WebApplicationFactory<Program> api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
