using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Errors;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Identity.GetCurrentUser;
using Yalfan.Application.Identity.Login;
using Yalfan.Application.Identity.Logout;
using Yalfan.Application.Identity.RefreshSession;
using Yalfan.Application.Identity.RequestLoginCode;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Api.Common.Security;

/// <summary>
/// One door's login routes (ADR 0046): the door the handlers are told, which the request cannot
/// choose; the route prefix, which is also the refresh cookie's path; the cookie's name; the
/// policy <c>/me</c> needs; and the rate limits of asking for and trying a code.
/// </summary>
public sealed record LoginDoorRoutes(
    LoginDoor Door,
    string RoutePrefix,
    string RefreshCookieName,
    string Policy,
    string CodeRateLimit,
    string LoginRateLimit,
    string Tag);

/// <summary>
/// Login with an SMS code, the same at every door (ADR 0012): ask for a code, log in with it,
/// renew, log out, and who is logged in. The access token goes in the body; the refresh token
/// only in an HttpOnly cookie, which the page's JavaScript cannot read, so a script injected into
/// the page cannot steal a long session. Each door has its own cookie, on its own path, so a
/// panel session and an app session never meet even on one host (ADR 0046).
/// </summary>
public static partial class SessionEndpoints
{
    public static RouteGroupBuilder MapSessionEndpoints(this IEndpointRouteBuilder endpoints, LoginDoorRoutes door)
    {
        ArgumentNullException.ThrowIfNull(door);

        var auth = endpoints.MapGroup(door.RoutePrefix).WithTags(door.Tag);

        auth.MapPost("/otp", async Task<Results<Ok<LoginCodeRequested>, ProblemHttpResult>> (
                LoginCodeRequest request,
                ICommandHandler<RequestLoginCodeCommand, LoginCodeRequested> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RequestLoginCodeCommand(request.MobileNumber, door.Door), cancellationToken)).ToOk())
            .AllowAnonymous()
            .RequireRateLimiting(door.CodeRateLimit);

        auth.MapPost("/login", async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> (
                LoginRequest request,
                ICommandHandler<LoginCommand, AuthSession> handler,
                HttpContext httpContext,
                ILoggerFactory loggers,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new LoginCommand(request.MobileNumber, request.Code, door.Door), cancellationToken);

                // With the IP, so many failed tries can be traced to where they came from, a list of
                // numbers tried included. Not the number: it is personal data.
                if (result.IsFailure && (result.Error == IdentityErrors.OtpInvalid || result.Error == IdentityErrors.OtpExpired))
                {
                    LogWrongCode(loggers.CreateLogger(typeof(SessionEndpoints)), door.Door, LoginRateLimits.ClientIp(httpContext));
                }

                return ToSessionResponse(result, httpContext, door);
            })
            .AllowAnonymous()
            .RequireRateLimiting(door.LoginRateLimit);

        auth.MapPost("/refresh", async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> (
                ICommandHandler<RefreshSessionCommand, AuthSession> handler,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                var command = new RefreshSessionCommand(httpContext.Request.Cookies[door.RefreshCookieName], door.Door);
                var result = await handler.Handle(command, cancellationToken);

                // A dead session's cookie is useless; a superseded one is about to be replaced
                // by the other tab's response, so it is left alone.
                if (result.IsFailure && result.Error == IdentityErrors.RefreshInvalid)
                {
                    DeleteRefreshCookie(httpContext, door);
                }

                return ToSessionResponse(result, httpContext, door);
            })
            .AllowAnonymous();

        auth.MapPost("/logout", async Task<NoContent> (
                ICommandHandler<LogoutCommand, LogoutResult> handler,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                await handler.Handle(new LogoutCommand(httpContext.Request.Cookies[door.RefreshCookieName]), cancellationToken);
                DeleteRefreshCookie(httpContext, door);
                return TypedResults.NoContent();
            })
            .AllowAnonymous();

        auth.MapGet("/me", async Task<Results<Ok<UserSummary>, ProblemHttpResult>> (
                IQueryHandler<GetCurrentUserQuery, UserSummary> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetCurrentUserQuery(), cancellationToken)).ToOk())
            .RequireAuthorization(door.Policy);

        return auth;
    }

    private static Results<Ok<SessionResponse>, ProblemHttpResult> ToSessionResponse(
        Result<AuthSession> result,
        HttpContext httpContext,
        LoginDoorRoutes door)
    {
        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        var session = result.Value;
        httpContext.Response.Cookies.Append(door.RefreshCookieName, session.RefreshToken, RefreshCookie(door, session.RefreshTokenExpiresAt));

        return TypedResults.Ok(new SessionResponse(session.AccessToken, session.AccessTokenExpiresAt, session.User));
    }

    private static void DeleteRefreshCookie(HttpContext httpContext, LoginDoorRoutes door) =>
        httpContext.Response.Cookies.Delete(door.RefreshCookieName, RefreshCookie(door, expires: null));

    /// <summary>
    /// HttpOnly: no script can read it. Secure: never sent over plain HTTP (browsers treat
    /// localhost as secure). SameSite=Strict: never sent by another site's page. Path: sent only
    /// to its door's auth routes, not with every API call, and never to the other door's.
    /// </summary>
    private static CookieOptions RefreshCookie(LoginDoorRoutes door, DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = door.RoutePrefix,
        Expires = expires,
        IsEssential = true,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "A login code that does not work was sent at the {Door} door from {ClientIp}")]
    private static partial void LogWrongCode(ILogger logger, LoginDoor door, string clientIp);
}

/// <summary>The number to send a login code to.</summary>
public sealed record LoginCodeRequest(string? MobileNumber);

/// <summary>The number and the code it was sent.</summary>
public sealed record LoginRequest(string? MobileNumber, string? Code);

/// <summary>A started or renewed session as the frontend receives it. The refresh token is in the cookie.</summary>
public sealed record SessionResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, UserSummary User);
