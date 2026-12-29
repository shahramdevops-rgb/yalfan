using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Security;
using Yalfan.Application.Identity.FindCustomerSession;

namespace Yalfan.Api.Common.Security;

/// <summary>
/// A customer's login at the store (ADR 0099): <c>Authorization: Customer {secret}</c>, sent by the store's own server, which
/// keeps the secret in his browser's cookie. A scheme of its own, asked for by <see cref="Policies.Customer"/> alone, so
/// the two never meet: a customer's secret is no token the panel's and the app's routes can read, and a staff or
/// contractor's token is none this can. The secret is looked up on every request, so a login that was ended is over at once.
/// </summary>
internal sealed class CustomerAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IQueryHandler<FindCustomerSessionQuery, CustomerSessionFound> sessions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Customer";

    /// <summary>Not <c>sub</c>, which says a user: a customer is none, and the audit would name him as one.</summary>
    public const string CustomerClaim = "customer";

    public const string SessionClaim = "customer_session";

    private const string Prefix = SchemeName + " ";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return AuthenticateResult.NoResult();
        }

        var found = await sessions.Handle(new FindCustomerSessionQuery(header[Prefix.Length..]), Context.RequestAborted);
        if (found.IsFailure)
        {
            return AuthenticateResult.Fail(found.Error.Code);
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(CustomerClaim, found.Value.CustomerId.ToString()),
                new Claim(SessionClaim, found.Value.SessionId.ToString()),
            ],
            SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}

/// <summary>Reads the customer and his login from the request's checked session.</summary>
internal sealed class HttpCurrentCustomer(IHttpContextAccessor accessor) : ICurrentCustomer
{
    public Guid? CustomerId => Claim(CustomerAuthenticationHandler.CustomerClaim);

    public Guid? SessionId => Claim(CustomerAuthenticationHandler.SessionClaim);

    private Guid? Claim(string name) =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(name)?.Value, out var id) ? id : null;
}
