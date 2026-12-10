using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// Staff login with an SMS code (ADR 0012), at the panel's door (ADR 0046): only the owner, a
/// manager or an operator gets a code or a session here. The routes are the same at every door
/// (<see cref="SessionEndpoints"/>); Development adds the route that shows the login code.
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

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapSessionEndpoints(Door);

        if (endpoints.ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            MapDevelopmentLoginCode(auth);
        }
    }

    /// <summary>
    /// With the log provider, the Development panel shows the login code on its page instead of
    /// sending the developer to the log. The route exists only in
    /// Development, where the API listens on this machine only, and it answers only while the
    /// code is still valid; it is left out of the OpenAPI contract (ADR 0012). A POST, so the
    /// mobile stays out of the address and the request log, as for <c>/otp</c>.
    /// </summary>
    private static void MapDevelopmentLoginCode(RouteGroupBuilder auth) =>
        auth.MapPost("/dev/otp", Results<Ok<DevelopmentLoginCode>, NotFound> (
                DevelopmentLoginCodeRequest request,
                HttpContext httpContext,
                IClock clock) =>
            {
                // With a real provider the outbox is empty: then there is nothing to show (ADR 0044).
                var outbox = httpContext.RequestServices.GetRequiredService<ISmsOutbox>();
                var mobile = MobileNumber.Create(request.MobileNumber);
                var kept = mobile.IsSuccess ? outbox.Last(mobile.Value, SmsKinds.LoginCode) : null;

                return kept is not null && clock.UtcNow - kept.SentAt < OtpCode.Lifetime
                    ? TypedResults.Ok(new DevelopmentLoginCode(kept.Message.Values["code"]))
                    : TypedResults.NotFound();
            })
            .AllowAnonymous()
            .ExcludeFromDescription();
}

/// <summary>Which number's login code the Development login page shows.</summary>
public sealed record DevelopmentLoginCodeRequest(string? MobileNumber);

/// <summary>The login code last "sent" to a number, shown on the Development login page.</summary>
public sealed record DevelopmentLoginCode(string Code);
