using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Identity.Sessions;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// Staff login with an SMS code (ADR 0012), at the panel's door (ADR 0046): only the owner, a
/// manager or an operator gets a code or a session here. The routes are the same at every door
/// (<see cref="SessionEndpoints"/>); Development adds the route that shows the login code
/// (<see cref="DevelopmentLoginCodeEndpoint"/>).
/// </summary>
public sealed class AuthEndpoints : IEndpointModule
{
    public const string RefreshCookieName = "yalfan_refresh";
    public const string RoutePrefix = "/panel/auth";

    public static readonly LoginDoorRoutes Door = new(
        LoginDoor.Panel,
        RoutePrefix,
        RefreshCookieName,
        Policies.Staff,
        LoginRateLimits.LoginCode,
        LoginRateLimits.Login,
        "Auth");

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapSessionEndpoints(Door).MapDevelopmentLoginCode(Door.Door.LoginCodeKind());
}
