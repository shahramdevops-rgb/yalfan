using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Yalfan.Application.Common.Security;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Identity;

namespace Yalfan.Api.Common.Security;

/// <summary>Names of the authorization policies used by endpoints.</summary>
public static class Policies
{
    /// <summary>Any staff role. Every <c>/panel</c> route needs it, so a contractor's or customer's token never reaches the panel.</summary>
    public const string Staff = "staff";

    public const string Owner = "owner";

    /// <summary>
    /// The owner and the manager, not the operator: for a step that moves money in or out of an
    /// account after the fact, such as correcting a check (ADR 0035), so the person who typed a
    /// mistake is not the one who undoes it alone.
    /// </summary>
    public const string OwnerOrManager = "owner-or-manager";

    /// <summary>
    /// A contractor, logged in at the app. Every <c>/app</c> route behind the login needs it, so a
    /// staff token never reaches the app's routes, as a contractor's never reaches the panel's
    /// (ADR 0046).
    /// </summary>
    public const string Contractor = "contractor";

    /// <summary>
    /// A customer, logged in at the store (ADR 0099): the one policy with an authentication of its own
    /// (<see cref="CustomerAuthenticationHandler"/>), so no token of the other doors is even read here, nor his there.
    /// </summary>
    public const string Customer = "customer";
}

public static class AuthenticationSetup
{
    /// <summary>Small tolerance for clocks that differ a little between machines.</summary>
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    /// <summary>The panel's and the app's logins, a token each request carries, and the customers' at the store.</summary>
    public static IServiceCollection AddLoginAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer()
            .AddScheme<AuthenticationSchemeOptions, CustomerAuthenticationHandler>(CustomerAuthenticationHandler.SchemeName, configureOptions: null);

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>((bearer, jwt, time) =>
            {
                // Keep the short claim names ("sub", "role") instead of the long .NET URIs.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = jwt.Value.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtClaimNames.Name,
                    RoleClaimType = JwtClaimNames.Role,
                    ClockSkew = ClockSkew,

                    // The lifetime is checked against the injected TimeProvider, the same clock
                    // that stamped the token, so tests that move time stay consistent.
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = time.GetUtcNow().UtcDateTime;
                        return expires is { } end && end > now - ClockSkew
                            && (notBefore is not { } start || start <= now + ClockSkew);
                    },
                };
            });

        services.AddAuthorizationBuilder()
            // Closed by default: an endpoint someone forgot to protect still needs a login. Any login,
            // a contractor's too, so every route also names its door's policy; a test checks each one
            // (ADR 0046).
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.Staff, policy => policy.RequireRole(
                nameof(Role.Owner), nameof(Role.Manager), nameof(Role.Operator)))
            .AddPolicy(Policies.Owner, policy => policy.RequireRole(nameof(Role.Owner)))
            .AddPolicy(Policies.OwnerOrManager, policy => policy.RequireRole(nameof(Role.Owner), nameof(Role.Manager)))
            .AddPolicy(Policies.Contractor, policy => policy.RequireRole(nameof(Role.Contractor)))
            .AddPolicy(Policies.Customer, policy => policy
                .AddAuthenticationSchemes(CustomerAuthenticationHandler.SchemeName)
                .RequireClaim(CustomerAuthenticationHandler.CustomerClaim));

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<ICurrentCustomer, HttpCurrentCustomer>();

        return services;
    }
}
