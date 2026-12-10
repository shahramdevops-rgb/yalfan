using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Identity;

/// <summary>
/// A contractor's login account follows his profile (ADR 0046): made with him, renamed and switched
/// off with him, his sessions ended when his number changes or he is switched off; never on the
/// users screen; guarded in the database; made by the migration for those entered before.
/// </summary>
public sealed class ContractorAccountTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _app = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task Adding_a_contractor_opens_his_account_with_no_number_of_its_own()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var contractor = await office.CreateContractorAsync(fullName: "رضا نوری");

        var account = await AccountOfAsync(contractor.Id());

        Assert.Equal(Role.Contractor, account.Role);
        Assert.Equal("رضا نوری", account.FullName);
        Assert.True(account.IsActive);
        Assert.Empty(account.LoginNumbers);
    }

    [Fact]
    public async Task A_new_name_reaches_his_account_and_his_next_token()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var mobile = ApiFactory.NextMobile();
        var id = (await office.CreateContractorAsync(fullName: "حسین موسوی", mobileNumber: mobile)).Id();
        var token = (await factory.AppLoginAsync(_app, mobile)).AppRefreshToken();

        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(office, id, "حسین موسوی‌نژاد", mobile)).StatusCode);
        var renewed = await _app.AppRefreshWith(token);

        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        Assert.Equal("حسین موسوی‌نژاد", (await renewed.Body()).GetProperty("user").GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task A_new_mobile_ends_his_sessions_and_only_the_new_one_gets_a_code()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var oldMobile = ApiFactory.NextMobile();
        var id = (await office.CreateContractorAsync(mobileNumber: oldMobile)).Id();
        var login = await factory.AppLoginAsync(_app, oldMobile);
        var accountId = (await login.Body()).GetProperty("user").GetProperty("id").GetGuid();
        var newMobile = ApiFactory.NextMobile();

        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(office, id, "حسن رضایی", newMobile)).StatusCode);

        Assert.Equal("identity.refresh_invalid", await (await _app.AppRefreshWith(login.AppRefreshToken())).ErrorCode());
        factory.Time.Advance(TimeSpan.FromMinutes(2));
        await _app.RequestAppCode(oldMobile);
        Assert.Equal(1, factory.Sms.CountFor(oldMobile, SmsKinds.AppLoginCode));

        var again = await factory.AppLoginAsync(_app, newMobile);
        Assert.Equal(accountId, (await again.Body()).GetProperty("user").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_session_whose_mobile_left_his_profile_does_not_renew_even_if_nothing_ended_it()
    {
        // A new mobile ends his sessions, but a login in flight is saved just after: a session
        // keeps the number it was opened with, and each renewal compares it with his profile
        // (ADR 0046 point 9). Changed in SQL here, so no session is ended.
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var mobile = ApiFactory.NextMobile();
        var id = (await office.CreateContractorAsync(mobileNumber: mobile)).Id();
        var token = (await factory.AppLoginAsync(_app, mobile)).AppRefreshToken();

        Assert.Null(await ExecuteAsync($"UPDATE contractors SET mobile_number = '{ApiFactory.NextMobile()}' WHERE id = '{id}'"));

        Assert.Equal("identity.refresh_invalid", await (await _app.AppRefreshWith(token)).ErrorCode());
    }

    [Fact]
    public async Task Saving_his_profile_with_the_same_mobile_keeps_his_sessions()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var mobile = ApiFactory.NextMobile();
        var id = (await office.CreateContractorAsync(mobileNumber: mobile)).Id();
        var token = (await factory.AppLoginAsync(_app, mobile)).AppRefreshToken();

        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(office, id, "حسن رضایی", mobile, notes: "کارگاه در خضر")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _app.AppRefreshWith(token)).StatusCode);
    }

    [Fact]
    public async Task Switched_off_he_cannot_renew_or_get_a_code_and_switched_on_he_logs_in_again()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var mobile = ApiFactory.NextMobile();
        var id = (await office.CreateContractorAsync(mobileNumber: mobile)).Id();
        var token = (await factory.AppLoginAsync(_app, mobile)).AppRefreshToken();

        Assert.Equal(HttpStatusCode.OK, (await office.PostAsync($"{ContractorApi.Contractors}/{id}/deactivate", null, Cancel)).StatusCode);

        Assert.Equal("identity.refresh_invalid", await (await _app.AppRefreshWith(token)).ErrorCode());
        Assert.False((await AccountOfAsync(id)).IsActive);
        factory.Time.Advance(TimeSpan.FromMinutes(2));
        await _app.RequestAppCode(mobile);
        Assert.Equal(1, factory.Sms.CountFor(mobile, SmsKinds.AppLoginCode));

        Assert.Equal(HttpStatusCode.OK, (await office.PostAsync($"{ContractorApi.Contractors}/{id}/activate", null, Cancel)).StatusCode);

        Assert.True((await AccountOfAsync(id)).IsActive);
        Assert.Equal(HttpStatusCode.OK, (await factory.AppLoginAsync(_app, mobile)).StatusCode);
    }

    [Fact]
    public async Task His_account_is_not_on_the_users_screen_and_cannot_be_changed_there()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var id = (await office.CreateContractorAsync()).Id();
        var accountId = (await AccountOfAsync(id)).Id;
        using var owner = await factory.CreateClientAsAsync(Role.Owner);

        var users = await (await owner.GetAsync("/panel/users", Cancel)).Body();
        var rename = await owner.PutAsJsonAsync($"/panel/users/{accountId}/name", new { fullName = "دیگری" }, Cancel);
        var role = await owner.PutAsJsonAsync($"/panel/users/{accountId}/role", new { role = "manager" }, Cancel);
        var off = await owner.PostAsync($"/panel/users/{accountId}/deactivate", null, Cancel);

        Assert.DoesNotContain(users.EnumerateArray(), user => user.GetProperty("id").GetGuid() == accountId);
        Assert.All(users.EnumerateArray(), user => Assert.NotEqual("contractor", user.GetProperty("role").GetString()));
        foreach (var response in new[] { rename, role, off })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("identity.user_not_found", await response.ErrorCode());
        }

        var account = await AccountOfAsync(id);
        Assert.Equal(Role.Contractor, account.Role);
        Assert.True(account.IsActive);
    }

    [Fact]
    public async Task The_database_keeps_one_account_per_contractor_and_the_role_with_the_link()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var id = (await office.CreateContractorAsync()).Id();

        var second = await ExecuteAsync(
            $"INSERT INTO users (id, full_name, role, is_active, created_at, contractor_id) VALUES (uuidv7(), 'دوم', 'Contractor', TRUE, now(), '{id}')");
        var withoutLink = await ExecuteAsync(
            "INSERT INTO users (id, full_name, role, is_active, created_at) VALUES (uuidv7(), 'بی‌پیوند', 'Contractor', TRUE, now())");
        var staffWithLink = await ExecuteAsync(
            $"UPDATE users SET role = 'Manager' WHERE contractor_id = '{id}'");

        Assert.Equal(PostgresErrorCodes.UniqueViolation, second);
        Assert.Equal(PostgresErrorCodes.CheckViolation, withoutLink);
        Assert.Equal(PostgresErrorCodes.CheckViolation, staffWithLink);
    }

    [Fact]
    public async Task The_migration_opens_an_account_for_every_contractor_already_entered_and_ends_old_sessions()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();

        // The database as it was before this task, with two contractors in it, one switched off, and
        // a staff session opened before sessions kept their number.
        await migrator.MigrateAsync("20261208171032_AddSentSms", Cancel);
        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var insert = new NpgsqlCommand(
                """
                INSERT INTO contractors (id, full_name, mobile_number, is_active, created_at) VALUES
                ('0193a9c0-0000-7000-8000-000000000101', 'علی', '09120000101', TRUE, '2026-11-25T08:00:00Z'),
                ('0193a9c0-0000-7000-8000-000000000102', 'رضا', '09120000102', FALSE, '2026-11-26T08:00:00Z');
                INSERT INTO users (id, full_name, role, is_active, created_at) VALUES
                ('0193a9c0-0000-7000-8000-000000000201', 'مدیر', 'Manager', TRUE, '2026-11-25T08:00:00Z');
                INSERT INTO refresh_tokens (id, user_id, family_id, token_hash, created_at, expires_at) VALUES
                ('0193a9c0-0000-7000-8000-000000000301', '0193a9c0-0000-7000-8000-000000000201',
                 '0193a9c0-0000-7000-8000-000000000301', 'old', '2026-12-01T08:00:00Z', '2026-12-08T08:00:00Z');
                """,
                connection);
            await insert.ExecuteNonQueryAsync(Cancel);
        }

        await migrator.MigrateAsync(cancellationToken: Cancel);

        // It has no number to check at its next renewal, so it is gone: one login with a code.
        Assert.False(await db.RefreshTokens.AnyAsync(Cancel));

        var accounts = await db.Users.AsNoTracking().Where(user => user.ContractorId != null).OrderBy(user => user.CreatedAt).ToListAsync(Cancel);
        Assert.Collection(
            accounts,
            ali =>
            {
                Assert.Equal(Guid.Parse("0193a9c0-0000-7000-8000-000000000101"), ali.ContractorId);
                Assert.Equal("علی", ali.FullName);
                Assert.Equal(Role.Contractor, ali.Role);
                Assert.True(ali.IsActive);
                Assert.Equal(DateTimeOffset.Parse("2026-11-25T08:00:00Z", System.Globalization.CultureInfo.InvariantCulture), ali.CreatedAt);
                Assert.Empty(ali.LoginNumbers);
                Assert.Equal(7, ali.Id.Version);
            },
            reza =>
            {
                Assert.Equal(Guid.Parse("0193a9c0-0000-7000-8000-000000000102"), reza.ContractorId);
                Assert.False(reza.IsActive);
            });
    }

    private async Task<User> AccountOfAsync(Guid contractorId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Users.AsNoTracking().Include(user => user.LoginNumbers).SingleAsync(user => user.ContractorId == contractorId, Cancel);
    }

    private static async Task<HttpResponseMessage> UpdateAsync(HttpClient office, Guid id, string fullName, string mobile, string? notes = null)
    {
        var stage = await office.SeededStageAsync("دوخت");
        return await office.PutAsJsonAsync(
            $"{ContractorApi.Contractors}/{id}",
            new { fullName, mobileNumber = mobile, stageIds = new[] { stage }, notes },
            Cancel);
    }

    /// <summary>Runs a statement as the table owner; returns the SQL state it failed with, or null.</summary>
    private async Task<string?> ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        try
        {
            await command.ExecuteNonQueryAsync(Cancel);
            return null;
        }
        catch (PostgresException exception)
        {
            return exception.SqlState;
        }
    }
}
