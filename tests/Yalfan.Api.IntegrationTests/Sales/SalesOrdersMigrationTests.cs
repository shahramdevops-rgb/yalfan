using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Sales;

/// <summary>
/// The text on delivery already in the database when the store begins to say the post's cost itself (task 12.2, ADR 0100): it
/// loses that one sentence, and a text the workshop has written in other words loses nothing.
/// </summary>
public sealed class SalesOrdersMigrationTests
{
    private const string This = "20261230194445_SalesOrders";

    [Fact]
    public async Task The_first_text_loses_its_sentence_of_the_posts_cost_and_gets_it_back_on_the_way_back()
    {
        await using var db = await NewAsync();
        var migrator = db.GetService<IMigrator>();
        var before = await DeliveryAsync(db);
        Assert.Contains("هزینهٔ پست", before, StringComparison.Ordinal);

        await migrator.MigrateAsync(This, Cancel);

        var after = await DeliveryAsync(db);
        Assert.DoesNotContain("هزینهٔ پست", after, StringComparison.Ordinal);
        Assert.Equal(before.Split('\n').Where(line => !line.StartsWith("هزینهٔ پست", StringComparison.Ordinal)), after.Split('\n'));

        await migrator.MigrateAsync(Before(db), Cancel);
        Assert.Equal(before.Split('\n').Order(), (await DeliveryAsync(db)).Split('\n').Order());
        await migrator.MigrateAsync(This, Cancel);
        Assert.Equal(after, await DeliveryAsync(db));
    }

    [Fact]
    public async Task A_text_the_workshop_wrote_itself_stays_as_it_is()
    {
        await using var db = await NewAsync();
        const string own = "با پست می‌فرستیم؛ هزینهٔ پست ۳٬۰۰۰٬۰۰۰ ریال است.";
        await using (var connection = new NpgsqlConnection(db.Database.GetConnectionString()))
        {
            await connection.OpenAsync(Cancel);
            await using var write = new NpgsqlCommand("UPDATE store_notes SET text = @own WHERE kind = 'Delivery' AND locale = 'fa'", connection);
            write.Parameters.AddWithValue("own", own);
            Assert.Equal(1, await write.ExecuteNonQueryAsync(Cancel));
        }

        await db.GetService<IMigrator>().MigrateAsync(This, Cancel);

        Assert.Equal(own, await DeliveryAsync(db));
    }

    /// <summary>The database as it was before this migration.</summary>
    private static async Task<AppDbContext> NewAsync()
    {
        var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(await ApiFactory.CreateDatabaseConnectionStringAsync()).UseSnakeCaseNamingConvention().Options,
            new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        await db.GetService<IMigrator>().MigrateAsync(Before(db), Cancel);
        return db;
    }

    private static string Before(AppDbContext db) =>
        db.Database.GetMigrations().TakeWhile(migration => migration != This).Last();

    private static Task<string> DeliveryAsync(AppDbContext db) =>
        db.Database.SqlQuery<string>($"SELECT text AS \"Value\" FROM store_notes WHERE kind = 'Delivery' AND locale = 'fa'").SingleAsync(Cancel);
}
