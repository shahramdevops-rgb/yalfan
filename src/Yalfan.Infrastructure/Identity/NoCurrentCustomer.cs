using Yalfan.Application.Common.Security;

namespace Yalfan.Infrastructure.Identity;

/// <summary>No customer of the store: start-up work and background jobs, as for <see cref="NoCurrentUser"/>.</summary>
internal sealed class NoCurrentCustomer : ICurrentCustomer
{
    public Guid? CustomerId => null;

    public Guid? SessionId => null;
}
