using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Security;
using Yalfan.Application.Identity.Logout;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Identity.EndCustomerSession;

public sealed record EndCustomerSessionCommand;

/// <summary>Logs the customer out of the browser he asks from; his others stay as they are (ADR 0099).</summary>
internal sealed class EndCustomerSessionHandler(IAppDbContext db, ICurrentCustomer customer, IClock clock)
    : ICommandHandler<EndCustomerSessionCommand, LogoutResult>
{
    public async Task<Result<LogoutResult>> Handle(EndCustomerSessionCommand command, CancellationToken cancellationToken)
    {
        var session = await db.CustomerSessions.SingleOrDefaultAsync(each => each.Id == customer.SessionId, cancellationToken);
        if (session is null)
        {
            return new LogoutResult(SessionEnded: false);
        }

        session.End(clock.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        return new LogoutResult(SessionEnded: true);
    }
}
