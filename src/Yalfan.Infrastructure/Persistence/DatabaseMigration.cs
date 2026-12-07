using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Yalfan.Infrastructure.Persistence;

/// <summary>
/// Applies pending migrations with whatever connection string the services were given. Outside
/// Development it is the table owner's, and only the API's <c>migrate</c> command uses it: the
/// running API connects as <see cref="DatabaseRoles.Application"/> and cannot change the schema
/// (ADR 0008).
/// </summary>
public static class DatabaseMigration
{
    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}

/// <summary>The PostgreSQL roles of a deployed database (ADR 0008).</summary>
public static class DatabaseRoles
{
    /// <summary>
    /// The role the running API connects as: it reads and writes rows and takes sequence numbers,
    /// but owns nothing, so it cannot drop a table or the audit's append-only trigger (ADR 0013).
    /// Created with its password by the database's first start; its grants come from the
    /// migration <c>GrantApplicationRole</c>, so the role must exist before the first migration.
    /// </summary>
    public const string Application = "yalfan_app";
}
