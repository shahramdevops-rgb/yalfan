namespace Yalfan.Application.Common.Security;

/// <summary>
/// The store's customer making the current request, found from his session and from nothing the request says (ADR 0099);
/// nobody everywhere but at the customer's own routes. Apart from <see cref="ICurrentUser"/>: a customer is no user, and
/// the audit must not name him as one.
/// </summary>
public interface ICurrentCustomer
{
    Guid? CustomerId { get; }

    /// <summary>The login the request came with, so it alone is ended by logging out.</summary>
    Guid? SessionId { get; }
}
