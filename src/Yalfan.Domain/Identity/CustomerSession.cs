using Yalfan.Domain.Common;

namespace Yalfan.Domain.Identity;

/// <summary>
/// A customer's login at the store, on one browser (ADR 0099). One secret for its whole life, asked of the database on
/// every request, and not the short token and the rotating one of the panel's and the app's logins: the store's own
/// server holds it for him, and a page being drawn cannot put a new one in his browser. So it is ended at once, and
/// there is no token that works for ten minutes more. Only the secret's hash is stored.
/// </summary>
public sealed class CustomerSession : Entity
{
    /// <summary>
    /// From the login, never made longer by a visit: numbers change hands in Iran, and a phone is lent. The cookie in
    /// his browser lives as long, and the store's privacy page says it.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    private CustomerSession()
    {
    }

    private CustomerSession(Guid customerId, string tokenHash, DateTimeOffset createdAt)
    {
        CustomerId = customerId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = createdAt + Lifetime;
    }

    public Guid CustomerId { get; private set; }

    public string TokenHash { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When he logged out; null while he has not.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    public static CustomerSession Start(Guid customerId, string tokenHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        return new CustomerSession(customerId, tokenHash, now);
    }

    public void End(DateTimeOffset now) => EndedAt ??= now;
}
