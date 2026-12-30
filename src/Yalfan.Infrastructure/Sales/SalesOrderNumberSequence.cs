using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Sales;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Infrastructure.Sales;

/// <summary>Sales order numbers from the PostgreSQL sequence <see cref="Name"/> (ADR 0100).</summary>
internal sealed class SalesOrderNumberSequence(AppDbContext db) : ISalesOrderNumbers
{
    public const string Name = "sales_order_numbers";

    // nextval is outside any transaction: a number, once taken, is never handed out again, even
    // if the save that took it fails.
    public Task<int> NextAsync(CancellationToken cancellationToken) =>
        db.Database
            .SqlQuery<int>($"SELECT nextval('sales_order_numbers')::int AS \"Value\"")
            .SingleAsync(cancellationToken);
}
