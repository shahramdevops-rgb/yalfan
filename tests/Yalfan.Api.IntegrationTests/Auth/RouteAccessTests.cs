using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.Common.Security;

namespace Yalfan.Api.IntegrationTests.Auth;

/// <summary>
/// Every route names the door it belongs to (ADR 0046). The fallback policy only asks for a login,
/// and since 10.2 a contractor's token is a login too: a panel route that forgot the staff policy
/// would open to him, and an app route without the contractor policy to staff. So each route is
/// checked here, the login routes alone open to anyone, and a route outside both doors must be one
/// of the few known ones.
/// </summary>
public sealed class RouteAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly HashSet<string> PanelPolicies = [Policies.Staff, Policies.Owner, Policies.OwnerOrManager];

    private static readonly HashSet<string> AppPolicies = [Policies.Contractor];

    /// <summary>The routes that let anyone in: asking for a code, logging in, renewing and logging out.</summary>
    private static readonly HashSet<string> OpenRoutes =
    [
        "/panel/auth/otp", "/panel/auth/login", "/panel/auth/refresh", "/panel/auth/logout",
        "/app/auth/otp", "/app/auth/login", "/app/auth/refresh", "/app/auth/logout",
    ];

    /// <summary>Outside both doors: the stack's health check, the API documents (Development and Testing only), the tests' own sample.</summary>
    private static readonly HashSet<string> OutsideTheDoors = ["/health", "/openapi/{documentName}.json", "/sample"];

    [Fact]
    public void Every_panel_route_needs_a_staff_role_and_every_app_route_the_contractor_role()
    {
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        var wrong = new List<string>();

        foreach (var route in routes)
        {
            var pattern = route.RoutePattern.RawText ?? string.Empty;
            var method = string.Join(',', route.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []);
            var name = $"{method} {pattern}";
            var open = route.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            var policies = route.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy).OfType<string>().ToHashSet();

            var problem = Door(pattern) switch
            {
                "panel" => Check(open, pattern, policies, PanelPolicies, AppPolicies),
                "app" => Check(open, pattern, policies, AppPolicies, PanelPolicies),
                _ when OutsideTheDoors.Contains(pattern) => null,
                _ => "is outside both doors (/panel, /app)",
            };

            if (problem is not null)
            {
                wrong.Add($"{name} {problem}");
            }
        }

        Assert.Empty(wrong);

        // The check saw both doors, so it is not passing on an empty list.
        Assert.Contains(routes, route => route.RoutePattern.RawText == "/app/auth/me");
        Assert.True(routes.Count(route => Door(route.RoutePattern.RawText ?? string.Empty) == "panel") > 50);
    }

    private static string? Door(string pattern) =>
        pattern.StartsWith("/panel/", StringComparison.Ordinal) ? "panel"
        : pattern.StartsWith("/app/", StringComparison.Ordinal) ? "app"
        : null;

    private static string? Check(bool open, string pattern, HashSet<string> policies, HashSet<string> own, HashSet<string> other)
    {
        if (open)
        {
            return OpenRoutes.Contains(pattern) ? null : "lets anyone in";
        }

        if (!policies.Overlaps(own))
        {
            return "names no policy of its door";
        }

        return policies.Overlaps(other) ? "names a policy of the other door" : null;
    }
}
