using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Api.Common.Security;

/// <summary>
/// With the log provider, the Development login page of each door shows the login code on its
/// page instead of sending the developer to the log (ADR 0012): <c>/panel/auth/dev/otp</c> the
/// panel's code, <c>/app/auth/dev/otp</c> the app's (ADR 0049). Each reads only its own door's kind
/// of SMS, so neither shows the other's code. The route exists only in Development, where the API
/// listens on this machine only, and it answers only while the code is still valid; it is left out
/// of the OpenAPI documents. A POST, so the mobile stays out of the address and the request log, as
/// for <c>/otp</c>.
/// </summary>
public static class DevelopmentLoginCodeEndpoint
{
    public static void MapDevelopmentLoginCode(this RouteGroupBuilder auth, LoginDoor door)
    {
        ArgumentNullException.ThrowIfNull(auth);

        if (!((IEndpointRouteBuilder)auth).ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            return;
        }

        auth.MapPost("/dev/otp", Results<Ok<DevelopmentLoginCode>, NotFound> (
                DevelopmentLoginCodeRequest request,
                HttpContext httpContext,
                IClock clock) =>
            {
                // With a real provider the outbox is empty: then there is nothing to show (ADR 0044).
                var outbox = httpContext.RequestServices.GetRequiredService<ISmsOutbox>();
                var mobile = MobileNumber.Create(request.MobileNumber);
                var kept = mobile.IsSuccess ? outbox.Last(mobile.Value, door.LoginCodeKind()) : null;

                return kept is not null && clock.UtcNow - kept.SentAt < OtpCode.Lifetime
                    ? TypedResults.Ok(new DevelopmentLoginCode(kept.Message.Values["code"]))
                    : TypedResults.NotFound();
            })
            .AllowAnonymous()
            .ExcludeFromDescription();
    }
}

/// <summary>Which number's login code the Development login page shows.</summary>
public sealed record DevelopmentLoginCodeRequest(string? MobileNumber);

/// <summary>The login code last "sent" to a number at one door, shown on its Development login page.</summary>
public sealed record DevelopmentLoginCode(string Code);
