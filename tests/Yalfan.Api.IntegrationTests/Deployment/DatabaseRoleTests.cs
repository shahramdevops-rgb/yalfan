using Npgsql;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Api.IntegrationTests.Deployment;

/// <summary>
/// The running API connects as a role that can read and write rows but cannot change the
/// schema, and it refuses to start as one that can (ADR 0008). Why it matters: the owner of
/// <c>audit_entries</c> can drop its append-only trigger (ADR 0013). That the role's rights are
/// enough is proven by every other test, since the API connects as it in all of them.
/// </summary>
public sealed class DatabaseRoleTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("DROP TABLE audit_entries")]
    [InlineData("TRUNCATE audit_entries")]
    [InlineData("ALTER TABLE audit_entries DISABLE TRIGGER audit_entries_no_update_or_delete")]
    [InlineData("DROP TRIGGER audit_entries_no_update_or_delete ON audit_entries")]
    [InlineData("ALTER TABLE contractors ADD COLUMN intruder integer")]
    [InlineData("CREATE TABLE intruder (id integer)")]
    [InlineData("DROP SCHEMA public CASCADE")]
    [InlineData("SET session_replication_role = replica")]
    public async Task The_application_role_cannot_change_the_schema(string sql)
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => ExecuteAsync(factory.ApplicationConnectionString, sql));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
    }

    [Fact]
    public async Task The_application_role_has_no_rights_on_the_migration_history()
    {
        foreach (var right in new[] { "SELECT", "INSERT", "UPDATE", "DELETE" })
        {
            Assert.False(await ScalarAsync<bool>(
                factory.ConnectionString,
                $"SELECT has_table_privilege('{DatabaseRoles.Application}', '\"__EFMigrationsHistory\"', '{right}')"));
        }
    }

    [Fact]
    public async Task A_table_made_by_a_later_migration_is_open_to_the_application_role()
    {
        // Migrations run as the table owner, so the default privileges reach what they make next.
        var table = $"later_{Guid.NewGuid():N}";
        await ExecuteAsync(factory.ConnectionString, $"CREATE TABLE {table} (id integer GENERATED ALWAYS AS IDENTITY, note text)");
        try
        {
            await ExecuteAsync(factory.ApplicationConnectionString, $"INSERT INTO {table} (note) VALUES ('a'); UPDATE {table} SET note = 'b'; DELETE FROM {table};");
            Assert.Equal(0L, await ScalarAsync<long>(factory.ApplicationConnectionString, $"SELECT count(*) FROM {table}"));
        }
        finally
        {
            await ExecuteAsync(factory.ConnectionString, $"DROP TABLE {table}");
        }
    }

    [Fact]
    public void The_api_does_not_start_as_a_superuser()
    {
        // The tests' table owner is the container's superuser.
        using var api = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Database", factory.ConnectionString));

        Assert.ThrowsAny<Exception>(() => api.CreateClient());
    }

    [Fact]
    public async Task The_api_starts_as_another_role_with_the_application_rights()
    {
        // The control for the next two tests: the same kind of role, owning nothing, starts.
        var role = await CreateRoleWithApplicationRightsAsync();

        using var api = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Database", As(factory.ConnectionString, role)));
        using var client = api.CreateClient();

        Assert.True((await client.GetAsync("/health", Cancel)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task The_api_does_not_start_as_the_owner_of_a_table()
    {
        var role = await CreateRoleWithApplicationRightsAsync();
        var table = $"owned_{Guid.NewGuid():N}";
        await ExecuteAsync(factory.ConnectionString, $"CREATE TABLE {table} (id integer); ALTER TABLE {table} OWNER TO {role}");
        try
        {
            using var api = factory.WithWebHostBuilder(builder =>
                builder.UseSetting("ConnectionStrings:Database", As(factory.ConnectionString, role)));

            Assert.ThrowsAny<Exception>(() => api.CreateClient());
        }
        finally
        {
            await ExecuteAsync(factory.ConnectionString, $"DROP TABLE {table}");
        }
    }

    [Fact]
    public async Task The_api_does_not_start_as_the_owner_of_its_database()
    {
        // A database of its own, because its owner changes: the owner holds the public schema and
        // could drop it with everything in it.
        var role = await CreateRoleWithApplicationRightsAsync();
        var database = await ApiFactory.CreateDatabaseConnectionStringAsync();
        await ApiFactory.MigrateAsOwnerAsync(database);
        var name = new NpgsqlConnectionStringBuilder(database).Database;
        await ExecuteAsync(database, $"ALTER DATABASE {name} OWNER TO {role}");

        using var api = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Database", As(database, role)));

        Assert.ThrowsAny<Exception>(() => api.CreateClient());
    }

    [Fact]
    public async Task The_api_does_not_start_as_a_member_of_the_owner_of_a_table()
    {
        // A member holds the owner's power by inheritance or with SET ROLE.
        var owner = $"owner_{Guid.NewGuid():N}";
        var table = $"owned_{Guid.NewGuid():N}";
        await ExecuteAsync(factory.ConnectionString, $"CREATE ROLE {owner} NOLOGIN; CREATE TABLE {table} (id integer); ALTER TABLE {table} OWNER TO {owner}");
        var role = await CreateRoleWithApplicationRightsAsync(owner);
        try
        {
            using var api = factory.WithWebHostBuilder(builder =>
                builder.UseSetting("ConnectionStrings:Database", As(factory.ConnectionString, role)));

            Assert.ThrowsAny<Exception>(() => api.CreateClient());
        }
        finally
        {
            await ExecuteAsync(factory.ConnectionString, $"DROP TABLE {table}");
        }
    }

    [Fact]
    public async Task The_api_does_not_start_as_a_member_of_a_superuser()
    {
        var superuser = $"super_{Guid.NewGuid():N}";
        await ExecuteAsync(factory.ConnectionString, $"CREATE ROLE {superuser} SUPERUSER NOLOGIN");
        var role = await CreateRoleWithApplicationRightsAsync(superuser);

        using var api = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Database", As(factory.ConnectionString, role)));

        Assert.ThrowsAny<Exception>(() => api.CreateClient());
    }

    /// <summary>
    /// A login role holding the application role's rights, and those of the roles named, with the
    /// password <c>role</c>.
    /// </summary>
    private async Task<string> CreateRoleWithApplicationRightsAsync(params string[] alsoIn)
    {
        var role = $"test_{Guid.NewGuid():N}";
        var memberOf = string.Join(", ", [DatabaseRoles.Application, .. alsoIn]);
        await ExecuteAsync(factory.ConnectionString, $"CREATE ROLE {role} LOGIN PASSWORD 'role' IN ROLE {memberOf}");
        return role;
    }

    private static string As(string connectionString, string role) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Username = role, Password = "role" }.ConnectionString;

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(Cancel))!;
    }
}
