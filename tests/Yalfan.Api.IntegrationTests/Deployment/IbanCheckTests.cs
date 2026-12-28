using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Deployment;

/// <summary>
/// The API's <c>check-ibans</c> command (task 3.3b, ADR 0045): after a restore it reads every stored
/// IBAN with the configured key and counts how many open, because only the key they were written
/// with reads them (ADR 0019). Run here the way the command runs it, from services of its own, as
/// the application role. The tests of a class share one database, so each compares with what the
/// database holds instead of fixed numbers.
/// </summary>
public sealed class IbanCheckTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        // An IBAN in each of the three places one is stored: a contractor, a worker, and the bank
        // transfer an advance copies it onto.
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var contractor = (await client.CreateContractorAsync(iban: ContractorApi.Iban)).Id();
        await client.CreateWorkerAsync(iban: ContractorApi.OtherIban);
        await client.RecordTransferAsync(contractor, "advance", 1_000_000, factory.Services.GetRequiredService<IClock>().Today);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Every_stored_iban_opens_with_the_key_it_was_written_with()
    {
        var report = await CheckAsync(ApiFactory.IbanKey);

        Assert.Equal(0, report.Unreadable);
        Assert.Equal(await StoredAsync(), report.Read);
    }

    [Fact]
    public async Task It_reads_every_column_that_holds_an_iban()
    {
        var report = await CheckAsync(ApiFactory.IbanKey);

        Assert.Equal(
            ["bank_transfers.iban", "contractors.iban", "workers.iban"],
            report.Columns.Select(column => $"{column.Table}.{column.Column}"));
        Assert.All(report.Columns, column => Assert.True(column.Read > 0, $"{column.Table} holds none"));
    }

    [Fact]
    public async Task With_another_key_none_opens()
    {
        var report = await CheckAsync(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

        Assert.Equal(0, report.Read);
        Assert.Equal(await StoredAsync(), report.Unreadable);
    }

    [Fact]
    public async Task A_stored_iban_changed_in_the_database_is_counted_as_unreadable_and_the_rest_still_read()
    {
        // As the table owner, around the API, the way a damaged restore or a hand edit would.
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        var (id, stored) = await FirstContractorIbanAsync(connection);
        // One character inside the nonce, past "v1:": every bit of it counts, unlike the last
        // character before base64's padding.
        var changed = stored[..10] + (stored[10] == 'A' ? 'B' : 'A') + stored[11..];
        await SetContractorIbanAsync(connection, id, changed);
        try
        {
            var report = await CheckAsync(ApiFactory.IbanKey);

            Assert.Equal(1, report.Unreadable);
            Assert.Equal(1, report.Columns.Single(column => column.Table == "contractors").Unreadable);
            Assert.Equal(await StoredAsync() - 1, report.Read);
        }
        finally
        {
            await SetContractorIbanAsync(connection, id, stored);
        }
    }

    [Theory]
    [InlineData("sealed with the key, but its check digits are wrong")]
    [InlineData("not base64")]
    public async Task A_stored_value_that_is_no_iban_is_counted_as_unreadable(string what)
    {
        // Check digits 00 are never valid (ISO 13616 gives 02 to 98).
        var stored = what == "not base64"
            ? "v1:@@@@ not base64 @@@@"
            : new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }).Encrypt("IR000000000000000000000001");
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        var (id, original) = await FirstContractorIbanAsync(connection);
        await SetContractorIbanAsync(connection, id, stored);
        try
        {
            var report = await CheckAsync(ApiFactory.IbanKey);

            Assert.Equal(1, report.Unreadable);
            Assert.Equal(await StoredAsync() - 1, report.Read);
        }
        finally
        {
            await SetContractorIbanAsync(connection, id, original);
        }
    }

    [Fact]
    public async Task Without_a_key_it_stops_as_the_api_would()
    {
        await Assert.ThrowsAsync<OptionsValidationException>(() => CheckAsync(string.Empty));
    }

    /// <summary>Services of its own with this key, as the command's are, connected as the application role.</summary>
    private async Task<IbanCheckReport> CheckAsync(string ibanKey)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Database"] = factory.ApplicationConnectionString,
                ["Encryption:IbanKey"] = ibanKey,
            })
            .Build();

        await using var services = new ServiceCollection()
            .AddLogging()
            .AddInfrastructure(configuration)
            .BuildServiceProvider();
        return await IbanCheck.RunAsync(services, Cancel);
    }

    private async Task<int> StoredAsync()
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(
            "SELECT (SELECT count(iban) FROM contractors) + (SELECT count(iban) FROM workers) + (SELECT count(iban) FROM bank_transfers)",
            connection);
        return Convert.ToInt32(await command.ExecuteScalarAsync(Cancel), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<(Guid Id, string Stored)> FirstContractorIbanAsync(NpgsqlConnection connection)
    {
        await using var command = new NpgsqlCommand("SELECT id, iban FROM contractors WHERE iban IS NOT NULL ORDER BY id LIMIT 1", connection);
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        Assert.True(await reader.ReadAsync(Cancel));
        return (reader.GetGuid(0), reader.GetString(1));
    }

    private static async Task SetContractorIbanAsync(NpgsqlConnection connection, Guid id, string stored)
    {
        await using var command = new NpgsqlCommand("UPDATE contractors SET iban = @stored WHERE id = @id", connection);
        command.Parameters.AddWithValue("stored", stored);
        command.Parameters.AddWithValue("id", id);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Cancel));
    }
}
