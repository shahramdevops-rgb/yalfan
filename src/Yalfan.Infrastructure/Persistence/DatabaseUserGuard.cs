using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Yalfan.Infrastructure.Persistence;

/// <summary>
/// Stops the start outside Development when the API connects as a role that could change the
/// schema: a superuser, the database's owner (who owns the <c>public</c> schema and can drop it
/// with everything in it) or the owner of one of its tables, or a member of any of them, who
/// holds the same power by inheritance or with <c>SET ROLE</c>. Why a check and not a note in a
/// runbook: the owner can drop the audit's append-only trigger (ADR 0013), so the rule that the
/// running API never holds the owner's password must not depend on someone remembering it
/// (ADR 0008). Development keeps one user for both, and migrates on start.
/// </summary>
internal sealed class DatabaseUserGuard(
    IServiceScopeFactory scopeFactory,
    IOptions<DatabaseOptions> options,
    IHostEnvironment environment) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (environment.IsDevelopment() || options.Value.MigrateOnStartup)
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var canChangeSchema = await dbContext.Database
            .SqlQuery<bool>($"""
                SELECT EXISTS (SELECT 1 FROM pg_roles s WHERE s.rolsuper AND pg_has_role(current_user, s.oid, 'MEMBER'))
                    OR EXISTS (SELECT 1 FROM pg_database d WHERE d.datname = current_database() AND pg_has_role(current_user, d.datdba, 'MEMBER'))
                    OR EXISTS (SELECT 1 FROM pg_tables t WHERE t.schemaname = 'public' AND pg_has_role(current_user, t.tableowner, 'MEMBER'))
                    AS "Value"
                """)
            .SingleAsync(cancellationToken);

        if (canChangeSchema)
        {
            throw new InvalidOperationException(
                "The API connects to the database as a superuser or as the owner of the database or of its tables, or as a member of one. Outside Development it must connect as "
                + DatabaseRoles.Application + ", and only the migrate command uses the owner (ADR 0008).");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
