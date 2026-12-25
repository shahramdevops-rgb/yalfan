using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Catalog;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Infrastructure.Catalog;

/// <summary>The groups' and the prints' numbers from their PostgreSQL sequences (ADR 0090).</summary>
internal sealed class StoreNumberSequences(AppDbContext db) : IStoreNumbers
{
    public const string Categories = "category_numbers";

    public const string Prints = "print_numbers";

    // nextval is outside any transaction: a number, once taken, is never handed out again, even
    // if the save that took it fails.
    public Task<int> NextCategoryAsync(CancellationToken cancellationToken) =>
        db.Database
            .SqlQuery<int>($"SELECT nextval('category_numbers')::int AS \"Value\"")
            .SingleAsync(cancellationToken);

    public Task<int> NextPrintAsync(CancellationToken cancellationToken) =>
        db.Database
            .SqlQuery<int>($"SELECT nextval('print_numbers')::int AS \"Value\"")
            .SingleAsync(cancellationToken);
}
