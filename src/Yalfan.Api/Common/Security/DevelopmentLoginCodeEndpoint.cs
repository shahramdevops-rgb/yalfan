using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Api.Common.Security;

/// <summary>
/// With the log provider, the Development login page of each door shows the login code on its
/// page instead of sending the developer to the log (ADR 0012): <c>/panel/auth/dev/otp</c> the
/// panel's code, <c>/app/auth/dev/otp</c> the app's (ADR 0049), <c>/customer/auth/dev/otp</c> the store's (ADR 0099). Each reads only its own door's kind
/// of SMS, so neither shows the other's code. The route exists only in Development, where the API
/// listens on this machine only, and it answers only while the code is still valid; it is left out
/// of the OpenAPI documents. A POST, so the mobile stays out of the address and the request log, as
/// for <c>/otp</c>. The code is sent a moment after <c>/otp</c> answers (ADR 0054), so the route
/// first waits, at most <see cref="SendWait"/>, for the codes handed over to be sent.
/// </summary>
public static class DevelopmentLoginCodeEndpoint
{
    /// <summary>Far longer than the log provider takes; short enough that a page asking for no code is not held.</summary>
    public static readonly TimeSpan SendWait = TimeSpan.FromSeconds(2);

    public static void MapDevelopmentLoginCode(this RouteGroupBuilder auth, string loginCodeKind)
    {
        ArgumentNullException.ThrowIfNull(auth);

        if (!((IEndpointRouteBuilder)auth).ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            return;
        }

        auth.MapPost("/dev/otp", async Task<Results<Ok<DevelopmentLoginCode>, NotFound>> (
                DevelopmentLoginCodeRequest request,
                HttpContext httpContext,
                ILoginCodeSender loginCodes,
                IClock clock) =>
            {
                using (var wait = CancellationTokenSource.CreateLinkedTokenSource(httpContext.RequestAborted))
                {
                    wait.CancelAfter(SendWait);
                    try
                    {
                        await loginCodes.WhenIdleAsync(wait.Token);
                    }
                    catch (OperationCanceledException) when (!httpContext.RequestAborted.IsCancellationRequested)
                    {
                        // Still sending after the wait: whatever was kept so far is shown.
                    }
                }

                // With a real provider the outbox is empty: then there is nothing to show (ADR 0044).
                var outbox = httpContext.RequestServices.GetRequiredService<ISmsOutbox>();
                var mobile = MobileNumber.Create(request.MobileNumber);
                var kept = mobile.IsSuccess ? outbox.Last(mobile.Value, loginCodeKind) : null;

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
