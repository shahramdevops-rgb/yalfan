using System.Security.Cryptography;
using Npgsql;
using Testcontainers.PostgreSql;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Api.IntegrationTests.Infrastructure;

/// <summary>
/// One PostgreSQL container for the whole test run; each test class gets its own database in
/// it. The container is removed when the run ends. It has the deployed database's two roles
/// (ADR 0008): the container's own user owns the tables and migrates them, and
/// <see cref="DatabaseRoles.Application"/>, made here before any migration as the deployed
/// database makes it on its first start, is the one the API connects as.
/// </summary>
internal static class PostgresServer
{
    private static readonly Lazy<Task<PostgreSqlContainer>> Container = new(StartAsync);

    /// <summary>The application role's password, new for each run.</summary>
    public static string ApplicationPassword { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));

    public static Task<PostgreSqlContainer> GetAsync() => Container.Value;

    /// <summary>The same database as the application role, for the API.</summary>
    public static string AsApplication(string ownerConnectionString) =>
        new NpgsqlConnectionStringBuilder(ownerConnectionString)
        {
            Username = DatabaseRoles.Application,
            Password = ApplicationPassword,
        }.ConnectionString;

    private static async Task<PostgreSqlContainer> StartAsync()
    {
        // The same major version as docker-compose.yml. Every test class has a database and a
        // connection pool of its own, and the application role cannot use the slots PostgreSQL
        // keeps for superusers, so the default of 100 connections is too few for a whole run.
        // A run held 298 at once on 1405/10/08, 71 classes and some 30 hosts more: raise it as they grow.
        var container = new PostgreSqlBuilder("postgres:18")
            .WithCommand("-c", "max_connections=500")
            .Build();
        await container.StartAsync();

        await using var connection = new NpgsqlConnection(container.GetConnectionString());
        await connection.OpenAsync();
        await using var create = new NpgsqlCommand(
            $"CREATE ROLE {DatabaseRoles.Application} LOGIN PASSWORD '{ApplicationPassword}'", connection);
        await create.ExecuteNonQueryAsync();

        return container;
    }
}
