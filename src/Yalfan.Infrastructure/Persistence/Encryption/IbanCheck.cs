using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Yalfan.Domain.Common;

namespace Yalfan.Infrastructure.Persistence.Encryption;

/// <summary>
/// Reads every stored IBAN with the configured key and counts how many open (ADR 0045, task
/// 3.3b). It is the API's <c>check-ibans</c> command, run after a database is restored from a
/// backup: the backup holds the IBANs encrypted, and only the key they were written with reads
/// them (ADR 0019), so a restore is proven only once they read back.
/// <para>
/// Each stored value is read as text and opened on its own, outside EF's value converter, so one
/// value that does not open is counted instead of stopping the read, and the cipher is the one
/// these services were given, never one cached inside a shared EF model. The columns come from
/// the model, by type, as <see cref="IbanMapping"/> finds them, so a table that gets an IBAN
/// later is read too. Nothing but counts leaves here: no IBAN, no row.
/// </para>
/// </summary>
public static class IbanCheck
{
    /// <summary>Throws when the key is missing or malformed, as the API's start would.</summary>
    public static async Task<IbanCheckReport> RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);

        _ = services.GetRequiredService<IOptions<EncryptionOptions>>().Value;

        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cipher = scope.ServiceProvider.GetRequiredService<IbanCipher>();

        var columns = new List<IbanColumnCount>();
        await dbContext.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            foreach (var (table, column) in IbanColumns(dbContext.Model))
            {
                columns.Add(await CountAsync(dbContext, cipher, table, column, cancellationToken));
            }
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync();
        }

        return new IbanCheckReport(columns);
    }

    private static IEnumerable<(StoreObjectIdentifier Table, string Column)> IbanColumns(IModel model) =>
        model.GetEntityTypes()
            .Where(entityType => entityType.GetTableName() is not null)
            .SelectMany(entityType =>
            {
                var table = StoreObjectIdentifier.Table(entityType.GetTableName()!, entityType.GetSchema());
                return entityType.GetDeclaredProperties()
                    .Where(property => property.ClrType == typeof(Iban))
                    .Select(property => (table, property.GetColumnName(table)!));
            })
            .OrderBy(pair => pair.table.Name, StringComparer.Ordinal)
            .ThenBy(pair => pair.Item2, StringComparer.Ordinal);

    private static async Task<IbanColumnCount> CountAsync(
        AppDbContext dbContext, IbanCipher cipher, StoreObjectIdentifier table, string column, CancellationToken cancellationToken)
    {
        // The names come from the model, never from input; quoted all the same.
        var from = table.Schema is null ? Quote(table.Name) : $"{Quote(table.Schema)}.{Quote(table.Name)}";
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
#pragma warning disable CA2100 // Identifiers from the EF model, quoted; no input reaches this text.
        command.CommandText = $"SELECT {Quote(column)} FROM {from} WHERE {Quote(column)} IS NOT NULL";
#pragma warning restore CA2100

        var read = 0;
        var unreadable = 0;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (Opens(cipher, reader.GetString(0)))
            {
                read++;
            }
            else
            {
                unreadable++;
            }
        }

        return new IbanColumnCount(table.Name, column, read, unreadable);
    }

    /// <summary>It opens with the key and what it holds is an IBAN whose check digits are right.</summary>
    private static bool Opens(IbanCipher cipher, string stored)
    {
        try
        {
            return Iban.Create(cipher.Decrypt(stored)).IsSuccess;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return false;
        }
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}

/// <summary>How many stored IBANs opened with the key, column by column.</summary>
public sealed record IbanCheckReport(IReadOnlyList<IbanColumnCount> Columns)
{
    public int Read => Columns.Sum(column => column.Read);

    public int Unreadable => Columns.Sum(column => column.Unreadable);
}

/// <summary>One IBAN column: the values that opened and those that did not.</summary>
public sealed record IbanColumnCount(string Table, string Column, int Read, int Unreadable);
