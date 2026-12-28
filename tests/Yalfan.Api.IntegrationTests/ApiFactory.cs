using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Security;
using Yalfan.Api.Endpoints.Panel;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Api.IntegrationTests.Sample;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Notifications;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure;
using Yalfan.Infrastructure.Catalog;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests;

/// <summary>
/// The real API in memory, on its own PostgreSQL database, with a clock the test moves and an
/// SMS sender the test reads. The "Testing" environment keeps Development settings out. The
/// database is set up as the deployed one (ADR 0008): migrated by the table owner, while the API
/// connects as the application role, so every test also proves that role's rights are enough.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SeededOwnerMobile = "09120000000";

    /// <summary>The seeded owner's second number, on his other phone (ADR 0026).</summary>
    public const string SeededOwnerSecondMobile = "09120000009";

    /// <summary>A second owner account with one number, as the developer's is.</summary>
    public const string SeededSecondOwnerMobile = "09120000008";

    /// <summary>
    /// In the day's late summary's numbers beside the seeded owner's first (ADR 0057); no user has
    /// it until a test gives it to one.
    /// </summary>
    public const string LateSummaryStaffMobile = "09120000007";

    /// <summary>In the day's late summary's numbers too, and never any user's: it never gets one.</summary>
    public const string LateSummaryStrangerMobile = "09120000006";

    /// <summary>
    /// One IBAN key for every test class, unlike the JWT key: the IBAN cipher lives inside the EF
    /// model, which EF Core may build once and reuse for every API in the test run (ADR 0019), so
    /// they must all use the same key.
    /// </summary>
    public static readonly string IbanKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// A bank account of the workshop's in every test database, for the payments of tests that are not about it (task
    /// 7.1c): a payment always leaves one, and only the owner and the manager can add it.
    /// </summary>
    public static readonly Guid BankAccountId = Guid.Parse("0193a9c0-0000-7000-8000-0000000000ba");

    private static int _nextMobile = 1000;

    /// <summary>This class's own, and the same for each API a test makes of it (<c>WithWebHostBuilder</c>), so a login at one holds at the other.</summary>
    private readonly string _signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    private string _connectionString = string.Empty;

    public FakeTimeProvider Time { get; } = new(TimeProvider.System.GetUtcNow());

    public CapturingSmsSender Sms { get; } = new();

    /// <summary>
    /// This test class's own database as the table owner, for checks that must go around EF. A
    /// guard in the database (a trigger, a foreign key) is proven with it, because it must stop
    /// the owner too.
    /// </summary>
    public string ConnectionString => _connectionString;

    /// <summary>The same database as the application role, the way the API connects to it.</summary>
    public string ApplicationConnectionString => PostgresServer.AsApplication(_connectionString);

    /// <summary>Where this test class's API keeps its photos; removed with the class.</summary>
    public string PhotosDirectory { get; } = Path.Combine(Path.GetTempPath(), $"yalfan-photos-{Guid.NewGuid():N}");

    /// <summary>A database of its own on the same server, for tests that build their own DbContext.</summary>
    public static async Task<string> CreateDatabaseConnectionStringAsync()
    {
        var container = await PostgresServer.GetAsync();
        return new NpgsqlConnectionStringBuilder(container.GetConnectionString())
        {
            Database = $"yalfan_test_{Guid.NewGuid():N}",
        }.ConnectionString;
    }

    public async ValueTask InitializeAsync()
    {
        var container = await PostgresServer.GetAsync();
        _connectionString = new NpgsqlConnectionStringBuilder(container.GetConnectionString())
        {
            Database = $"yalfan_test_{Guid.NewGuid():N}",
        }.ConnectionString;

        await MigrateAsOwnerAsync(_connectionString);
        await AddBankAccountAsync();

        // A login code is sent a moment after the login answers (ADR 0054): reading the captured
        // codes first waits for it, so a test reads the code its request asked for.
        Sms.WaitForLoginCodes = () => WaitForLoginCodesAsync().GetAwaiter().GetResult();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(PhotosDirectory))
        {
            Directory.Delete(PhotosDirectory, recursive: true);
        }
    }

    /// <summary>Waits, ten seconds at most, until every login code handed over has been sent and recorded.</summary>
    public async Task WaitForLoginCodesAsync()
    {
        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await Services.GetRequiredService<ILoginCodeSender>().WhenIdleAsync(wait.Token);
    }

    /// <summary>
    /// One round of the SMS queue now (ADR 0054): the due messages sent, the deliveries asked
    /// about. The worker also runs one every few seconds; rounds never overlap.
    /// </summary>
    public Task RunSmsRoundAsync() =>
        Services.GetRequiredService<SmsQueueDispatcher>().RunOnceAsync(TestContext.Current.CancellationToken);

    /// <summary>
    /// Asks whether the day's late messages are due and runs them if so (ADR 0057), in a scope of
    /// its own, as the worker does every minute in the real API; answers whether it ran. The worker
    /// itself is left out of the tests (<see cref="ConfigureWebHost"/>).
    /// </summary>
    public async Task<bool> RunLateNoticesAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ILateNoticeRun>().RunIfDueAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Creates and migrates the database as its owner, through the same code as the deployment's
    /// <c>migrate</c> command (ADR 0008). The application role exists already (PostgresServer), so
    /// the migrations grant it its rights.
    /// </summary>
    internal static async Task MigrateAsOwnerAsync(string ownerConnectionString)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Database"] = ownerConnectionString,
                ["Encryption:IbanKey"] = IbanKey,
            })
            .Build();

        await using var services = new ServiceCollection()
            .AddLogging()
            .AddInfrastructure(configuration)
            .BuildServiceProvider();
        await DatabaseMigration.MigrateAsync(services, CancellationToken.None);

        // The owner's idle connections would stay open for minutes and take the slots the API needs.
        await using var owner = new NpgsqlConnection(ownerConnectionString);
        NpgsqlConnection.ClearPool(owner);
    }

    /// <summary>Straight to the database, before the API starts, so no test finds it in the audit; added long before any payment's day.</summary>
    private async Task AddBankAccountAsync()
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "insert into money_accounts (id, name, kind, opened_on, is_active) values (@id, 'حساب آزمون', 'Bank', '2026-01-01', true)", connection);
        command.Parameters.AddWithValue("id", BankAccountId);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>A mobile number no other test uses, so codes and limits never mix.</summary>
    public static string NextMobile() =>
        "0912" + Interlocked.Increment(ref _nextMobile).ToString("D7", CultureInfo.InvariantCulture);

    /// <summary>Adds a user straight to the database; returns his mobile.</summary>
    public Task<string> CreateUserAsync(Role role) => CreateUserAsync(role, NextMobile());

    /// <summary>Adds a user with this mobile straight to the database; returns the mobile.</summary>
    public async Task<string> CreateUserAsync(Role role, string mobile)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Users.Add(User.Create($"Test {role}", MobileNumber.Create(mobile).Value, role, Time.GetUtcNow()).Value);
        await db.SaveChangesAsync();
        return mobile;
    }

    public async Task DeactivateAsync(string mobile)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var number = MobileNumber.Create(mobile).Value;
        var user = await db.Users.SingleAsync(u => u.LoginNumbers.Any(n => n.MobileNumber == number));
        Assert.True(user.Deactivate().IsSuccess);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Adds an owner account with these numbers straight to the database, as the configuration
    /// would; returns its id. Each test gets its own, so switching numbers off never leaks.
    /// </summary>
    public async Task<Guid> CreateOwnerAccountAsync(params string[] mobiles)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var owner = User.Create("Test Owner Account", MobileNumber.Create(mobiles[0]).Value, Role.Owner, Time.GetUtcNow()).Value;
        foreach (var mobile in mobiles.Skip(1))
        {
            Assert.True(owner.AddLoginNumber(MobileNumber.Create(mobile).Value).IsSuccess);
        }

        db.Users.Add(owner);
        await db.SaveChangesAsync();
        return owner.Id;
    }

    /// <summary>The id of the login number row for this number.</summary>
    public async Task<Guid> LoginNumberIdAsync(string mobile)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var number = MobileNumber.Create(mobile).Value;
        var user = await db.Users.AsNoTracking()
            .SingleAsync(u => u.LoginNumbers.Any(n => n.MobileNumber == number), TestContext.Current.CancellationToken);
        return user.LoginNumbers.Single(n => n.MobileNumber == number).Id;
    }

    /// <summary>The id of the user who logs in with this number.</summary>
    public async Task<Guid> UserIdOfAsync(string mobile)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var number = MobileNumber.Create(mobile).Value;
        return await db.Users
            .Where(u => u.LoginNumbers.Any(n => n.MobileNumber == number))
            .Select(u => u.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A client on https, so the Secure refresh cookie is kept and sent like in a browser.</summary>
    public HttpClient CreateBrowserClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    /// <summary>Asks for a code, reads it from the captured SMS and logs in.</summary>
    public async Task<SessionResponse> LoginAsync(HttpClient client, string mobile)
    {
        var cancel = TestContext.Current.CancellationToken;
        (await client.PostAsJsonAsync("/panel/auth/otp", new { mobileNumber = mobile }, cancel)).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync(
            "/panel/auth/login", new { mobileNumber = mobile, code = Sms.LastCodeFor(mobile) }, cancel);
        response.EnsureSuccessStatusCode();

        var session = (await response.Content.ReadFromJsonAsync<SessionResponse>(Json.Options, cancel))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return session;
    }

    /// <summary>
    /// Asks the app's door for a contractor's code, reads it from the captured SMS and logs in
    /// (ADR 0046); returns the answer, whose cookie holds the app's refresh token.
    /// </summary>
    public async Task<HttpResponseMessage> AppLoginAsync(HttpClient client, string mobile)
    {
        var cancel = TestContext.Current.CancellationToken;
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostAsJsonAsync("/app/auth/otp", new { mobileNumber = mobile }, cancel)).StatusCode);

        var response = await client.PostAsJsonAsync(
            "/app/auth/login", new { mobileNumber = mobile, code = Sms.LastCodeFor(mobile, SmsKinds.AppLoginCode) }, cancel);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return response;
    }

    /// <summary>A logged-in client for a new user with this role.</summary>
    public async Task<HttpClient> CreateClientAsAsync(Role role)
    {
        var client = CreateBrowserClient();
        await LoginAsync(client, await CreateUserAsync(role));
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("ConnectionStrings:Database", ApplicationConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "false");

        // The test server gives a request no client IP, so every request of a class would count
        // against one limit; LoginRateLimitTests sets small ones with an IP per request.
        builder.UseSetting("LoginRateLimits:CodesPerWindow", "1000000");
        builder.UseSetting("LoginRateLimits:LoginsPerWindow", "1000000");
        builder.UseSetting("Sms:Provider", "Log");
        builder.UseSetting("Jwt:SigningKey", _signingKey);
        builder.UseSetting("Encryption:IbanKey", IbanKey);
        builder.UseSetting("Photos:Directory", PhotosDirectory);
        builder.UseSetting("Identity:Owners:0:FullName", "Seeded Owner");
        builder.UseSetting("Identity:Owners:0:MobileNumbers:0", SeededOwnerMobile);
        builder.UseSetting("Identity:Owners:0:MobileNumbers:1", SeededOwnerSecondMobile);
        builder.UseSetting("Identity:Owners:1:FullName", "Second Owner");
        builder.UseSetting("Identity:Owners:1:MobileNumbers:0", SeededSecondOwnerMobile);
        builder.UseSetting("LateNotices:SummaryTo", $"{SeededOwnerMobile}, {LateSummaryStaffMobile},{LateSummaryStrangerMobile}");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender>(Sms);

            // The late messages' worker would run a day's run whenever a test moves the clock past
            // a return day after 09:00, and queue messages that test never asked for; the tests run
            // the day's run themselves (RunLateNoticesAsync).
            services.Remove(services.Single(service =>
                service.ServiceType == typeof(IHostedService) && service.ImplementationType == typeof(LateNoticeDispatcher)));

            // The photos' sweep would run as each class's API starts, over the folder a test is just
            // filling; PhotoSweepTests runs it, and its worker, itself.
            services.Remove(services.Single(service =>
                service.ServiceType == typeof(IHostedService) && service.ImplementationType == typeof(PhotoSweeper)));

            services.AddUseCases(typeof(ApiFactory).Assembly);
            services.AddSingleton<IEndpointModule, SampleEndpoints>();
        });
    }
}
