using Yalfan.Domain.Common;

namespace Yalfan.Domain.Parties;

/// <summary>
/// A buyer of the store, known by his mobile alone (ADR 0099): made the first time a right code proves the number is
/// his, never when a code is only asked for, since anyone can type anyone's number. Not a <c>User</c>: the users are the
/// workshop's own people, and nothing that lists or checks them should have to leave the store's buyers out. His name
/// and his addresses come with his order (12.2, 12.1b).
/// </summary>
public sealed class Customer : Entity
{
    private Customer()
    {
    }

    private Customer(MobileNumber mobileNumber, DateTimeOffset createdAt)
    {
        MobileNumber = mobileNumber;
        CreatedAt = createdAt;
    }

    /// <summary>One customer per number. A staff user's or a contractor's number may be a customer's too (ADR 0020).</summary>
    public MobileNumber MobileNumber { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public static Customer Register(MobileNumber mobileNumber, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(mobileNumber);
        return new Customer(mobileNumber, now);
    }
}
