using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Ledger;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Infrastructure.Ledger;

/// <summary>Settlement numbers from the PostgreSQL sequence <see cref="Name"/> (ADR 0040).</summary>
internal sealed class SettlementNumberSequence(AppDbContext db) : ISettlementNumbers
{
    public const string Name = "settlement_numbers";

    // nextval is outside any transaction: a number, once taken, is never handed out again, even
    // if the save that took it fails.
    public Task<int> NextAsync(CancellationToken cancellationToken) =>
        db.Database
            .SqlQuery<int>($"SELECT nextval('settlement_numbers')::int AS \"Value\"")
            .SingleAsync(cancellationToken);
}
