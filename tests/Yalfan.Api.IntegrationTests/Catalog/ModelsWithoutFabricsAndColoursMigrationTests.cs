using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// The models stored before task 2.12c (ADR 0082): their bags of a fabric, colour and size go with the
/// colour list, and everything else a model has stays as it was.
/// </summary>
public sealed class ModelsWithoutFabricsAndColoursMigrationTests
{
    /// <summary>The migration before this one.</summary>
    private const string Before = "20261224150802_BagMeasures";

    private const string This = "20261224161448_ModelsWithoutFabricsAndColours";

    [Fact]
    public async Task The_bags_and_the_colours_go_and_the_model_its_order_its_store_bag_and_the_audit_stay()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        await using var db = Db(connectionString);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Before, Cancel);

        // A model in two sizes, a bag of it in production's old sense, an order of it, and one in the store.
        await ExecuteAsync(
            connectionString,
            """
            INSERT INTO fabrics (id, is_active) VALUES ('0193a9c0-0000-7000-8000-0000000000f1', TRUE);
            INSERT INTO fabric_translations (fabric_id, locale, name) VALUES ('0193a9c0-0000-7000-8000-0000000000f1', 'fa', 'برزنت');
            INSERT INTO colours (id, is_active) VALUES ('0193a9c0-0000-7000-8000-0000000000c1', TRUE);
            INSERT INTO colour_translations (colour_id, locale, name) VALUES ('0193a9c0-0000-7000-8000-0000000000c1', 'fa', 'مشکی');
            INSERT INTO products (id, number, category_id, is_active, is_in_store, price, price_currency, created_at)
            VALUES ('0193a9c0-0000-7000-8000-000000000101', 101, NULL, TRUE, TRUE, 38000000, 'IRR', now());
            INSERT INTO product_translations (product_id, locale, name) VALUES ('0193a9c0-0000-7000-8000-000000000101', 'fa', 'کوله مدرسه');
            INSERT INTO product_sizes (id, product_id, position, width_cm)
            VALUES ('0193a9c0-0000-7000-8000-000000000051', '0193a9c0-0000-7000-8000-000000000101', 1, 30), ('0193a9c0-0000-7000-8000-000000000052', '0193a9c0-0000-7000-8000-000000000101', 2, NULL);
            INSERT INTO product_size_translations (product_size_id, locale, name)
            VALUES ('0193a9c0-0000-7000-8000-000000000051', 'fa', 'کوچک'), ('0193a9c0-0000-7000-8000-000000000052', 'fa', 'بزرگ');
            INSERT INTO product_variants (id, product_id, number, sku, fabric_id, colour_id, size_id, is_active)
            VALUES ('0193a9c0-0000-7000-8000-000000000b01', '0193a9c0-0000-7000-8000-000000000101', 1, '101-1', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c1', '0193a9c0-0000-7000-8000-000000000051', TRUE);
            INSERT INTO product_patterns (id, product_id, number, fabric_id, created_at)
            VALUES ('0193a9c0-0000-7000-8000-000000000a01', '0193a9c0-0000-7000-8000-000000000101', 1, '0193a9c0-0000-7000-8000-0000000000f1', now());
            INSERT INTO production_orders (id, number, product_id, status, revision, opened_at)
            VALUES ('0193a9c0-0000-7000-8000-000000000201', 1, '0193a9c0-0000-7000-8000-000000000101', 'Open', 1, now());
            INSERT INTO production_order_lines (id, production_order_id, size_id, quantity)
            VALUES ('0193a9c0-0000-7000-8000-000000000301', '0193a9c0-0000-7000-8000-000000000201', '0193a9c0-0000-7000-8000-000000000052', 70);
            INSERT INTO audit_entries (id, occurred_at, actor, entity_type, entity_id, action, changes) VALUES
            ('0193a9c0-0000-7000-8000-000000000e01', now(), 'System', 'product_variants', '0193a9c0-0000-7000-8000-000000000b01', 'Created', '{"sku": {"old": null, "new": "101-1"}}'),
            ('0193a9c0-0000-7000-8000-000000000e02', now(), 'System', 'colours', '0193a9c0-0000-7000-8000-0000000000c1', 'Created', '{"isActive": {"old": null, "new": true}}');
            """);

        await migrator.MigrateAsync(This, Cancel);

        Assert.Equal(["fabrics"], await TablesAsync(connectionString));

        // Read by the model as it is today, so with every later migration too: at this one alone the
        // database has no table a later task adds (11.5d's prints).
        await migrator.MigrateAsync(cancellationToken: Cancel);
        var product = await db.Products.AsNoTracking().Include(p => p.Sizes).SingleAsync(Cancel);
        Assert.Equal((101, "کوله مدرسه", true, 38_000_000L), (product.Number, product.PersianName, product.IsInStore, product.Price!.Amount));
        Assert.Equal([("کوچک", (int?)30), ("بزرگ", null)], product.Sizes.Select(size => (size.PersianName, size.Measures.Width)));
        var order = await db.ProductionOrders.AsNoTracking().Include(o => o.Lines).SingleAsync(Cancel);
        Assert.Equal(((Guid?)product.Sizes[1].Id, 70), (Assert.Single(order.Lines).SizeId, order.TotalQuantity));
        var pattern = await db.ProductPatterns.AsNoTracking().SingleAsync(Cancel);
        Assert.Equal("برزنت", (await db.Fabrics.AsNoTracking().SingleAsync(f => f.Id == pattern.FabricId, Cancel)).PersianName);
        Assert.Equal(["colours", "product_variants"], await db.AuditEntries.Select(entry => entry.EntityType).Order().ToListAsync(Cancel));

        // Back with the tables empty, and here again.
        await migrator.MigrateAsync(Before, Cancel);
        Assert.Equal(["colour_translations", "colours", "fabrics", "product_variants"], await TablesAsync(connectionString));
        await migrator.MigrateAsync(This, Cancel);
        Assert.Equal(["fabrics"], await TablesAsync(connectionString));
        await migrator.MigrateAsync(cancellationToken: Cancel);
        Assert.Equal(1, await db.Products.CountAsync(Cancel));
    }

    /// <summary>Which of the four tables of the old bags' names the database has.</summary>
    private static async Task<List<string>> TablesAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(
            """
            SELECT table_name FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN ('product_variants', 'colours', 'colour_translations', 'fabrics')
            ORDER BY table_name COLLATE "C"
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        var tables = new List<string>();
        while (await reader.ReadAsync(Cancel))
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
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
