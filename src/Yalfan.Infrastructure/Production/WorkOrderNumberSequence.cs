using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Production;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Infrastructure.Production;

/// <summary>Work order numbers from the PostgreSQL sequence <see cref="Name"/> (ADR 0003).</summary>
internal sealed class WorkOrderNumberSequence(AppDbContext db) : IWorkOrderNumbers
{
    public const string Name = "work_order_numbers";

    // nextval is outside any transaction: a number, once taken, is never handed out again, even
    // if the save that took it fails.
    public Task<int> NextAsync(CancellationToken cancellationToken) =>
        db.Database
            .SqlQuery<int>($"SELECT nextval('work_order_numbers')::int AS \"Value\"")
            .SingleAsync(cancellationToken);
}
