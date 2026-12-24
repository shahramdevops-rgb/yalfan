using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Serilog.Core;
using Serilog.Events;
using Yalfan.Domain.Audit;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;

namespace Yalfan.Api.IntegrationTests.Audit;

/// <summary>The audit as the running API writes it, on the real schema with its trigger.</summary>
public sealed class AuditTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Adding_a_user_records_who_did_it_when_and_the_new_values()
    {
        using var client = factory.CreateBrowserClient();
        var owner = await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Owner));
        var mobile = ApiFactory.NextMobile();

        var response = await client.PostAsJsonAsync(
            "/panel/users", new { fullName = "Zahra Ahmadi", mobileNumber = mobile, role = "operator" }, Cancel);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        var userId = created.GetProperty("id").GetGuid();

        var entry = Assert.Single(await EntriesFor("users", userId));
        Assert.Equal(AuditAction.Created, entry.Action);
        Assert.Equal(AuditActor.User, entry.Actor);
        Assert.Equal(owner.User.Id, entry.UserId);
        Assert.Equal(factory.Time.GetUtcNow(), entry.OccurredAt, TimeSpan.FromMilliseconds(1));
        Assert.Matches("^[0-9a-f]{32}$", entry.TraceId);

        var changes = Parse(entry.Changes);
        Assert.Equal("Zahra Ahmadi", changes.GetProperty("fullName").GetProperty("new").GetString());
        Assert.Equal("Operator", changes.GetProperty("role").GetProperty("new").GetString());
        Assert.True(changes.GetProperty("isActive").GetProperty("new").GetBoolean());
        Assert.False(changes.GetProperty("fullName").TryGetProperty("old", out _));
        Assert.False(changes.TryGetProperty("id", out _));

        // The number is a row of its own (ADR 0026), created in the same save, naming its user.
        var numberId = created.GetProperty("loginNumbers")[0].GetProperty("id").GetGuid();
        var number = Assert.Single(await EntriesFor("user_login_numbers", numberId));
        Assert.Equal(AuditAction.Created, number.Action);
        Assert.Equal(entry.OccurredAt, number.OccurredAt);
        var numberChanges = Parse(number.Changes);
        Assert.Equal(mobile, numberChanges.GetProperty("mobileNumber").GetProperty("new").GetString());
        Assert.Equal(userId.ToString(), numberChanges.GetProperty("userId").GetProperty("new").GetString());
    }

    /// <summary>
    /// The tests run many APIs in one process, and one that stops closes Serilog's shared logger.
    /// While they all logged through it, an API that was just starting then got no logger, for its
    /// whole life, and with nobody listening ASP.NET Core gives a request no trace id: its audit had
    /// none (ADR 0011, task 3.9f). The logger is closed here at that very moment.
    /// </summary>
    [Fact]
    public async Task An_api_that_starts_while_another_stops_records_the_trace_id_its_log_line_carries()
    {
        using var client = factory.CreateBrowserClient();
        await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Owner));
        var line = new RequestLine("/panel/users");

        using var starting = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Jwt:SigningKey", factory.Services.GetRequiredService<IConfiguration>()["Jwt:SigningKey"]);
            builder.UseSetting("Serilog:MinimumLevel:Default", "Information");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<ILogEventSink>(line);

                // First, so it is made before the web server, which asks for its logger as it is made.
                services.Insert(0, ServiceDescriptor.Singleton<IHostedService>(provider =>
                {
                    provider.GetRequiredService<ILoggerFactory>();
                    Serilog.Log.CloseAndFlush();
                    return new NoWork();
                }));
            });
        });
        using var late = starting.CreateClient();
        late.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;

        var response = await late.PostAsJsonAsync(
            "/panel/users", new { fullName = "Zahra Ahmadi", mobileNumber = ApiFactory.NextMobile(), role = "operator" }, Cancel);
        var userId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();

        var entry = Assert.Single(await EntriesFor("users", userId));
        Assert.Matches("^[0-9a-f]{32}$", entry.TraceId);

        // The line is written a moment after the answer is sent.
        var logged = await line.Written.WaitAsync(TimeSpan.FromSeconds(10), Cancel);
        Assert.Equal(entry.TraceId, logged.TraceId?.ToHexString());
    }

    [Fact]
    public async Task A_change_records_only_the_field_that_changed_with_old_and_new()
    {
        var mobile = await factory.CreateUserAsync(Role.Operator);
        var userId = await UserIdOf(mobile);

        await factory.DeactivateAsync(mobile);

        var entry = Assert.Single(await EntriesFor("users", userId), e => e.Action == AuditAction.Updated);
        // Compared as JSON: jsonb stores keys in its own order.
        var changes = Parse(entry.Changes);
        var isActive = Assert.Single(changes.EnumerateObject());
        Assert.Equal("isActive", isActive.Name);
        Assert.True(isActive.Value.GetProperty("old").GetBoolean());
        Assert.False(isActive.Value.GetProperty("new").GetBoolean());

        // Outside a request nobody is logged in: the system made the change.
        Assert.Equal(AuditActor.System, entry.Actor);
        Assert.Null(entry.UserId);
    }

    [Fact]
    public async Task Saving_without_a_real_change_records_nothing()
    {
        var mobile = await factory.CreateUserAsync(Role.Operator);
        var userId = await UserIdOf(mobile);
        await factory.DeactivateAsync(mobile);

        await factory.DeactivateAsync(mobile);

        Assert.Single(await EntriesFor("users", userId), e => e.Action == AuditAction.Updated);
    }

    [Fact]
    public async Task Logging_in_and_renewing_record_no_audit_entries()
    {
        using var client = factory.CreateBrowserClient();
        await factory.LoginAsync(client, await factory.CreateUserAsync(Role.Operator));
        (await client.PostAsync("/panel/auth/refresh", null, Cancel)).EnsureSuccessStatusCode();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.AuditEntries.AnyAsync(
            e => e.EntityType == "otp_codes" || e.EntityType == "refresh_tokens", Cancel));
    }

    [Fact]
    public async Task The_seeded_owner_is_recorded_as_created_by_the_system()
    {
        var ownerId = await UserIdOf(ApiFactory.SeededOwnerMobile);

        var entry = Assert.Single(await EntriesFor("users", ownerId));
        Assert.Equal(AuditAction.Created, entry.Action);
        Assert.Equal(AuditActor.System, entry.Actor);
        Assert.Null(entry.UserId);
    }

    [Theory]
    [InlineData("update audit_entries set changes = '{}'")]
    [InlineData("delete from audit_entries")]
    [InlineData("truncate audit_entries")]
    public async Task The_database_refuses_to_change_or_delete_audit_entries(string sql)
    {
        // Make sure there is at least one entry to change.
        await factory.CreateUserAsync(Role.Operator);

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Cancel));
        Assert.Contains("append-only", exception.MessageText, StringComparison.Ordinal);
    }

    private async Task<List<AuditEntry>> EntriesFor(string entityType, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entityId = id.ToString();
        return await db.AuditEntries.AsNoTracking()
            .Where(e => e.EntityType == entityType && e.EntityId == entityId)
            .OrderBy(e => e.OccurredAt)
            .ToListAsync(Cancel);
    }

    private Task<Guid> UserIdOf(string mobile) => factory.UserIdOfAsync(mobile);

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>The API's log line of the first request to this path.</summary>
    private sealed class RequestLine(string path) : ILogEventSink
    {
        private readonly TaskCompletionSource<LogEvent> _written = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<LogEvent> Written => _written.Task;

        public void Emit(LogEvent logEvent)
        {
            if (logEvent.Properties.TryGetValue("RequestPath", out var value)
                && value is ScalarValue { Value: string requested }
                && requested == path
                && logEvent.Properties.ContainsKey("StatusCode"))
            {
                _written.TrySetResult(logEvent);
            }
        }
    }

    private sealed class NoWork : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
