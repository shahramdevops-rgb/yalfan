using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// The groups and the prints stored before task 11.6c (ADR 0090): each gets its number in the order they were added, and
/// the next one added goes on after them.
/// </summary>
public sealed class StoreAddressNumbersMigrationTests
{
    /// <summary>The migration before this one.</summary>
    private const string Before = "20261225065456_StorePagePhotos";

    private const string This = "20261225135724_StoreAddressNumbers";

    [Fact]
    public async Task Those_there_are_numbered_as_they_were_added_and_the_next_goes_on_after_them()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).UseSnakeCaseNamingConvention().Options,
            new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Before, Cancel);

        // Three groups and two prints, stored in another order than they were added in, one of each switched off.
        await ReadAsync(
            connectionString,
            """
            INSERT INTO categories (id, is_active) VALUES
            ('0193a9c0-0003-7000-8000-000000000001', TRUE), ('0193a9c0-0001-7000-8000-000000000001', TRUE), ('0193a9c0-0002-7000-8000-000000000001', FALSE);
            INSERT INTO prints (id, is_active) VALUES
            ('0193a9c0-0005-7000-8000-000000000001', FALSE), ('0193a9c0-0004-7000-8000-000000000001', TRUE);
            SELECT 0;
            """);

        // Here, back, and here again.
        await migrator.MigrateAsync(This, Cancel);
        await migrator.MigrateAsync(Before, Cancel);
        await migrator.MigrateAsync(This, Cancel);

        Assert.Equal([1, 2, 3], await ReadAsync(connectionString, "SELECT number FROM categories ORDER BY id"));
        Assert.Equal([4], await ReadAsync(connectionString, "SELECT nextval('category_numbers')::int"));
        Assert.Equal([1, 2], await ReadAsync(connectionString, "SELECT number FROM prints ORDER BY id"));
        Assert.Equal([3], await ReadAsync(connectionString, "SELECT nextval('print_numbers')::int"));
    }

    private static async Task<List<int>> ReadAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        var rows = new List<int>();
        while (await reader.ReadAsync(Cancel))
        {
            rows.Add(reader.GetInt32(0));
        }

        return rows;
    }
}
