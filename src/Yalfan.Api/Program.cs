using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Serilog;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Logging;
using Yalfan.Api.Common.OpenApi;
using Yalfan.Api.Common.Security;
using Yalfan.Application;
using Yalfan.Infrastructure;
using Yalfan.Infrastructure.Persistence;

// Logs failures that happen before the configured logger exists (bad configuration, a failed
// migration); without it a crash at start leaves no trace. Replaced once the host is built.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Sinks and levels come from the "Serilog" section of appsettings (console always, Seq in
    // Development).
    builder.Services.AddSerilog((services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services));

    // Enums travel as camelCase names ("operator"), never numbers: reordering an enum must not
    // change what the API means (ADR 0012).
    // Numbers travel as JSON numbers only. The web default also accepts "5" for 5, which makes
    // the OpenAPI contract say "integer or string" and the panel's types "number | string"
    // (ADR 0014).
    builder.Services.ConfigureHttpJsonOptions(options =>
    {
        options.SerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    });

    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddErrorHandling();
    builder.Services.AddStaffAuthentication();
    builder.Services.AddReverseProxy(builder.Configuration);
    builder.Services.AddLoginRateLimits(builder.Configuration);
    builder.Services.AddEndpointModules(typeof(Program).Assembly);
    builder.Services.AddApiDocuments();

    var app = builder.Build();

    // `migrate`: applies pending migrations and exits without starting the API. It is the
    // deployment's own step, run with the table owner's connection string, which the running
    // API never holds (ADR 0008). Nothing else is checked or started, so it needs no other key.
    if (args is ["migrate"])
    {
        await DatabaseMigration.MigrateAsync(app.Services, CancellationToken.None);
        Log.Information("Database migrations are up to date.");
        return 0;
    }

    // First, so everything after it sees the client's IP and scheme, not the proxy's (ADR 0008).
    app.UseForwardedHeaders();

    // Outermost of the rest, so the logged status is the one the caller really received.
    app.UseRequestLogging();
    // Before the error handler, so its answers carry the header too (ADR 0025).
    app.UseNoStoreForPanel();
    app.UseErrorHandling();

    // After the error handling, so a refusal gets its ProblemDetails body and code.
    app.UseRateLimiter();

    app.UseAuthentication();
    app.UseAuthorization();

    // 200 "Healthy" when the API runs and can reach its database, 503 otherwise.
    app.MapHealthChecks("/health").AllowAnonymous();
    app.MapEndpointModules();
    app.MapApiDocuments();

    await app.RunAsync();
    return 0;
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    // HostAbortedException is how `dotnet ef` and the test host stop the app on purpose.
    Log.Fatal(exception, "The API stopped because of an unexpected error");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}
