using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;

namespace Yalfan.Api.IntegrationTests.Auth;

/// <summary>
/// Every route names the door it belongs to (ADR 0046). The fallback policy only asks for a login,
/// and since 10.2 a contractor's token is a login too: a panel route that forgot the staff policy
/// would open to him, and an app route without the contractor policy to staff. So each route is
/// checked here, the login routes alone open to anyone, and a route outside both doors must be one
/// of the few known ones. The store's door (ADR 0060) is the one open by design: every route in it
/// lets anyone in, so every one must only read, and name no policy of either door. The customer's door (ADR 0099) needs his
/// own policy, which reads no token of the others.
/// </summary>
public sealed class RouteAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly HashSet<string> PanelPolicies = [Policies.Staff, Policies.Owner, Policies.OwnerOrManager];

    private static readonly HashSet<string> AppPolicies = [Policies.Contractor];

    private static readonly HashSet<string> CustomerPolicies = [Policies.Customer];

    /// <summary>The routes that let anyone in: asking for a code, logging in, renewing and logging out.</summary>
    private static readonly HashSet<string> OpenRoutes =
    [
        "/panel/auth/otp", "/panel/auth/login", "/panel/auth/refresh", "/panel/auth/logout",
        "/app/auth/otp", "/app/auth/login", "/app/auth/refresh", "/app/auth/logout",
        "/customer/auth/otp", "/customer/auth/login",
    ];

    /// <summary>
    /// Outside both doors: the stack's health check, the API documents (Development and Testing only),
    /// the bags' photos as files (ADR 0067), the tests' own sample.
    /// </summary>
    private static readonly HashSet<string> OutsideTheDoors =
    [
        "/health", "/openapi/{documentName}.json", "/photos/{id:guid}/{width:int}.avif", "/photos/{id:guid}/{width:int}.jpg", "/sample",
    ];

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
                "panel" => Check(open, pattern, policies, PanelPolicies, [.. AppPolicies, .. CustomerPolicies]),
                "app" => Check(open, pattern, policies, AppPolicies, [.. PanelPolicies, .. CustomerPolicies]),
                "customer" => Check(open, pattern, policies, CustomerPolicies, [.. PanelPolicies, .. AppPolicies]),
                "store" => CheckStore(open, method, policies),
                _ when OutsideTheDoors.Contains(pattern) => null,
                _ => "is outside the doors (/panel, /app, /store, /customer)",
            };

            if (problem is not null)
            {
                wrong.Add($"{name} {problem}");
            }
        }

        Assert.Empty(wrong);

        // The check saw every door, so it is not passing on an empty list.
        Assert.Contains(routes, route => route.RoutePattern.RawText == "/app/auth/me");
        Assert.Contains(routes, route => route.RoutePattern.RawText == "/store/{locale}/catalog");
        Assert.Contains(routes, route => route.RoutePattern.RawText == "/customer/me");
        Assert.True(routes.Count(route => Door(route.RoutePattern.RawText ?? string.Empty) == "panel") > 50);
    }

    [Fact]
    public void No_app_or_customer_route_takes_the_person_it_reads_from_the_request()
    {
        // The app finds the contractor from the token's user (ADR 0047), the store its customer from his
        // session (ADR 0099): a route that took a contractor, a worker, a customer or a user, in its path, its query string or its body, or that built
        // a query or command naming one, would let one person point it at another's rows.
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(route => Door(route.RoutePattern.RawText ?? string.Empty) is "app" or "customer")
            .ToList();
        var naming = new List<string>();

        foreach (var route in routes)
        {
            var pattern = route.RoutePattern.RawText;
            naming.AddRange(route.RoutePattern.Parameters.Where(p => NamesAPerson(p.Name)).Select(p => $"{pattern} {{{p.Name}}}"));

            if (route.Metadata.GetMetadata<MethodInfo>() is not { } handler)
            {
                naming.Add($"{pattern} has no handler to read");
                continue;
            }

            foreach (var parameter in handler.GetParameters())
            {
                if (NamesAPerson(parameter.Name ?? string.Empty))
                {
                    naming.Add($"{pattern} takes {parameter.Name}");
                }

                naming.AddRange(Requests(parameter.ParameterType)
                    .SelectMany(request => request.GetProperties().Where(property => NamesAPerson(property.Name))
                        .Select(property => $"{pattern} binds or builds {request.Name}.{property.Name}")));
            }
        }

        Assert.Empty(naming);
        Assert.Contains(routes, route => route.RoutePattern.RawText == "/app/account");
        Assert.Contains(routes, route => route.RoutePattern.RawText == "/customer/me");

        static bool NamesAPerson(string name) =>
            name.Contains("contractor", StringComparison.OrdinalIgnoreCase)
            || name.Contains("worker", StringComparison.OrdinalIgnoreCase)
            || name.Contains("customer", StringComparison.OrdinalIgnoreCase)
            || name.Contains("user", StringComparison.OrdinalIgnoreCase);

        // The records a route binds from its body or query string, and the query or command it
        // hands its use case; services and plain values are not requests.
        static IEnumerable<Type> Requests(Type type)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() is var definition
                && (definition == typeof(IQueryHandler<,>) || definition == typeof(ICommandHandler<,>)))
            {
                yield return type.GetGenericArguments()[0];
            }
            else if (type.GetMethod("<Clone>$") is not null)
            {
                yield return type;
            }
        }
    }

    private static string? Door(string pattern) =>
        pattern.StartsWith("/panel/", StringComparison.Ordinal) ? "panel"
        : pattern.StartsWith("/app/", StringComparison.Ordinal) ? "app"
        : pattern.StartsWith("/store/", StringComparison.Ordinal) ? "store"
        : pattern.StartsWith("/customer/", StringComparison.Ordinal) ? "customer"
        : null;

    /// <summary>The store's door (ADR 0060): open to anyone, so read only, and with no staff or contractor policy.</summary>
    private static string? CheckStore(bool open, string method, HashSet<string> policies)
    {
        if (!open)
        {
            return "is in the store's door but asks for a login";
        }

        if (method != "GET")
        {
            return "is in the store's door, open to anyone, but does not only read";
        }

        return policies.Count > 0 ? "is in the store's door but names a policy" : null;
    }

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

        return policies.Overlaps(other) ? "names a policy of another door" : null;
    }
}
