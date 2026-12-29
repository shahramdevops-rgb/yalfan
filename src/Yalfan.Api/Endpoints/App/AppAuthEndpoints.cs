using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Identity.Sessions;

namespace Yalfan.Api.Endpoints.App;

/// <summary>
/// A contractor's login to the workers' and contractors' app with an SMS code (ADR 0046), the same
/// routes as the panel's (<see cref="SessionEndpoints"/>) under <c>/app/auth</c>: only an active
/// contractor's mobile gets a code here, worded with the app's host, and a session of 30 days from
/// its last renewal. The proxy forwards <c>/app/*</c> only from the app's own host, from 10.4 on.
/// Development adds the route that shows the app's login code (<see cref="DevelopmentLoginCodeEndpoint"/>).
/// </summary>
public sealed class AppAuthEndpoints : IEndpointModule
{
    /// <summary>Its own name, though the path already keeps it apart: on localhost both apps share cookies across ports.</summary>
    public const string RefreshCookieName = "yalfan_app_refresh";

    public const string RoutePrefix = "/app/auth";

    public static readonly LoginDoorRoutes Door = new(
        LoginDoor.App,
        RoutePrefix,
        RefreshCookieName,
        Policies.Contractor,
        LoginRateLimits.AppLoginCode,
        LoginRateLimits.AppLogin,
        "AppAuth");

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapSessionEndpoints(Door).MapDevelopmentLoginCode(Door.Door.LoginCodeKind());
}
