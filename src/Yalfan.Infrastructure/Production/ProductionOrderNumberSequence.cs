using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Production;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Infrastructure.Production;

/// <summary>Production order numbers from the PostgreSQL sequence <see cref="Name"/> (ADR 0034).</summary>
internal sealed class ProductionOrderNumberSequence(AppDbContext db) : IProductionOrderNumbers
{
    public const string Name = "production_order_numbers";

    // nextval is outside any transaction: a number, once taken, is never handed out again, even
    // if the save that took it fails.
    public Task<int> NextAsync(CancellationToken cancellationToken) =>
        db.Database
            .SqlQuery<int>($"SELECT nextval('production_order_numbers')::int AS \"Value\"")
            .SingleAsync(cancellationToken);
}
