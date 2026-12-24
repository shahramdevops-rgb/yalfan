using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Production;

/// <summary>
/// The orders stored before task 2.12 (ADR 0080): a line per fabric, colour and size becomes a line per
/// size, and no order's total moves, since its work orders were counted against it.
/// </summary>
public sealed class OrderPiecesPerSizeMigrationTests
{
    /// <summary>The migration before this one.</summary>
    private const string Before = "20261224120117_ProductPrice";

    [Fact]
    public async Task The_bags_of_one_size_become_one_line_and_every_order_keeps_its_total()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        await using var db = Db(connectionString);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Before, Cancel);

        // Order 1, of a model in two sizes: black and navy small, black large. Order 2, of a model with
        // none: black and navy.
        await ExecuteAsync(
            connectionString,
            """
            INSERT INTO fabrics (id, is_active) VALUES ('0193a9c0-0000-7000-8000-0000000000f1', TRUE);
            INSERT INTO colours (id, is_active) VALUES ('0193a9c0-0000-7000-8000-0000000000c1', TRUE), ('0193a9c0-0000-7000-8000-0000000000c2', TRUE);
            INSERT INTO products (id, number, category_id, is_active, created_at)
            VALUES ('0193a9c0-0000-7000-8000-000000000101', 101, NULL, TRUE, now()), ('0193a9c0-0000-7000-8000-000000000102', 102, NULL, TRUE, now());
            INSERT INTO product_sizes (id, product_id, position)
            VALUES ('0193a9c0-0000-7000-8000-000000000051', '0193a9c0-0000-7000-8000-000000000101', 1), ('0193a9c0-0000-7000-8000-000000000052', '0193a9c0-0000-7000-8000-000000000101', 2);
            INSERT INTO product_variants (id, product_id, number, sku, fabric_id, colour_id, size_id, is_active) VALUES
            ('0193a9c0-0000-7000-8000-000000000b01', '0193a9c0-0000-7000-8000-000000000101', 1, '101-1', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c1', '0193a9c0-0000-7000-8000-000000000051', TRUE),
            ('0193a9c0-0000-7000-8000-000000000b02', '0193a9c0-0000-7000-8000-000000000101', 2, '101-2', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c2', '0193a9c0-0000-7000-8000-000000000051', TRUE),
            ('0193a9c0-0000-7000-8000-000000000b03', '0193a9c0-0000-7000-8000-000000000101', 3, '101-3', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c1', '0193a9c0-0000-7000-8000-000000000052', TRUE),
            ('0193a9c0-0000-7000-8000-000000000b04', '0193a9c0-0000-7000-8000-000000000102', 1, '102-1', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c1', NULL, TRUE),
            ('0193a9c0-0000-7000-8000-000000000b05', '0193a9c0-0000-7000-8000-000000000102', 2, '102-2', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c2', NULL, TRUE);
            INSERT INTO production_orders (id, number, product_id, due_on, status, revision, opened_at) VALUES
            ('0193a9c0-0000-7000-8000-000000000201', 1, '0193a9c0-0000-7000-8000-000000000101', '2026-12-07', 'Open', 3, now()),
            ('0193a9c0-0000-7000-8000-000000000202', 2, '0193a9c0-0000-7000-8000-000000000102', NULL, 'Open', 1, now());
            INSERT INTO production_order_lines (id, production_order_id, variant_id, quantity) VALUES
            ('0193a9c0-0000-7000-8000-000000000301', '0193a9c0-0000-7000-8000-000000000201', '0193a9c0-0000-7000-8000-000000000b01', 100),
            ('0193a9c0-0000-7000-8000-000000000302', '0193a9c0-0000-7000-8000-000000000201', '0193a9c0-0000-7000-8000-000000000b02', 80),
            ('0193a9c0-0000-7000-8000-000000000303', '0193a9c0-0000-7000-8000-000000000201', '0193a9c0-0000-7000-8000-000000000b03', 70),
            ('0193a9c0-0000-7000-8000-000000000304', '0193a9c0-0000-7000-8000-000000000202', '0193a9c0-0000-7000-8000-000000000b04', 30),
            ('0193a9c0-0000-7000-8000-000000000305', '0193a9c0-0000-7000-8000-000000000202', '0193a9c0-0000-7000-8000-000000000b05', 20);
            """);

        await migrator.MigrateAsync(cancellationToken: Cancel);

        var orders = await db.ProductionOrders.AsNoTracking().Include(order => order.Lines).OrderBy(order => order.Number).ToListAsync(Cancel);
        Assert.Equal([250, 50], orders.Select(order => order.TotalQuantity));
        Assert.Equal([3, 1], orders.Select(order => order.Revision));
        Assert.Equal(
            [("51", 180), ("52", 70)],
            orders[0].Lines.Select(line => (line.SizeId!.Value.ToString()[^2..], line.Quantity)).Order());
        var withoutSize = Assert.Single(orders[1].Lines);
        Assert.Null(withoutSize.SizeId);

        // Its pieces no longer say which fabric and colour they were, so it does not go back.
        var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(Before, Cancel));
        Assert.StartsWith("OrderPiecesPerSize cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
        Assert.Equal(3, await db.ProductionOrders.SelectMany(order => order.Lines).CountAsync(Cancel));
    }

    [Fact]
    public async Task With_no_order_it_goes_back_and_comes_again()
    {
        await using var db = Db(await ApiFactory.CreateDatabaseConnectionStringAsync());
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(cancellationToken: Cancel);
        await migrator.MigrateAsync(Before, Cancel);
        await migrator.MigrateAsync(cancellationToken: Cancel);

        Assert.Empty(await db.Database.GetPendingMigrationsAsync(Cancel));
    }

    private static AppDbContext Db(string connectionString) =>
        new(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).UseSnakeCaseNamingConvention().Options,
            new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
