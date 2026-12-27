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
using Yalfan.Infrastructure.Assistant;
using Yalfan.Infrastructure.Catalog;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;

// Logs what stops the API, from before its configured logger exists (bad configuration) to after it
// is closed; without it a crash at start leaves no trace. Everything else goes to the host's own
// logger, `log` below: this one is shared by every host in the process, and the first to stop closes
// it for all (ADR 0011).
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Sinks and levels come from the "Serilog" section of appsettings (console always, Seq in
    // Development).
    builder.Services.AddSerilog(
        (services, logger) => logger
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services),
        preserveStaticLogger: true);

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

    // Disposed at the end, which is what writes out the last lines of its logger.
    await using var app = builder.Build();
    var log = app.Services.GetRequiredService<Serilog.ILogger>();

    // `migrate`: applies pending migrations and exits without starting the API. It is the
    // deployment's own step, run with the table owner's connection string, which the running
    // API never holds (ADR 0008). Nothing else is checked or started, so it needs no other key.
    if (args is ["migrate"])
    {
        await DatabaseMigration.MigrateAsync(app.Services, CancellationToken.None);
        log.Information("Database migrations are up to date.");
        return 0;
    }

    // `check-ibans`: reads every stored IBAN with the configured key and exits, printing only how
    // many opened (ADR 0045, task 3.3b). Run after a restore: only the key the IBANs were written
    // with reads them, so a restored database is proven only once they read back. It needs the
    // connection string and the IBAN key; the API's own role reads enough.
    if (args is ["check-ibans"])
    {
        var report = await IbanCheck.RunAsync(app.Services, CancellationToken.None);
        foreach (var column in report.Columns)
        {
            log.Information(
                "IBANs in {Table}.{Column}: {Read} read, {Unreadable} unreadable",
                column.Table, column.Column, column.Read, column.Unreadable);
        }

        if (report.Unreadable > 0)
        {
            log.Error(
                "IBANs read with the configured key: {Read} of {Total}; {Unreadable} unreadable, so the key is not the one they were written with, or they were changed",
                report.Read, report.Read + report.Unreadable, report.Unreadable);
            return 1;
        }

        log.Information("IBANs read with the configured key: {Read} of {Total}", report.Read, report.Read);
        if (report.Read == 0)
        {
            // Any well-formed key reads none of nothing, so this proves nothing about the key.
            log.Warning("No IBAN is stored, so this does not prove the key");
        }

        return 0;
    }

    // `check-photos`: makes one plain picture into a photo and removes it again (ADR 0067), so an
    // image without libvips, or a photos' folder the API may not write, is found by the stack's
    // check and not by the operator at the first photo. With --keep the photo stays, with no row,
    // for the stack's check of the backup (ADR 0074).
    if (args is ["check-photos"] or ["check-photos", "--keep"])
    {
        var keep = args is [_, "--keep"];
        var check = await PhotoCheck.RunAsync(app.Services, keep, CancellationToken.None);
        if (keep)
        {
            log.Information("A photo was made and kept here: {Copies} copies of {Photo}", check.Copies, check.Id);
        }
        else
        {
            log.Information("Photos can be made and kept here: {Copies} copies of one were made and removed", check.Copies);
        }

        return 0;
    }

    // `restore-photos`: gives back the photos the database uses whose folder is missing, from the
    // stream scripts/restore.ps1 sends on standard input, each decrypted on the developer's machine
    // (ADR 0075). With --missing it only names them. It needs the connection string and the photos'
    // folder; the API's own role reads enough. The lines below are read by restore.ps1.
    if (args is ["restore-photos"] or ["restore-photos", "--missing"])
    {
        if (args is [_, "--missing"])
        {
            var missing = await PhotoRestore.MissingAsync(app.Services, CancellationToken.None);
            foreach (var id in missing)
            {
                log.Information("Missing photo {Photo}", id);
            }

            log.Information("Photos in use with no folder: {Count}", missing.Count);
            return 0;
        }

        await using var input = Console.OpenStandardInput();
        var report = await PhotoRestore.RunAsync(app.Services, input, CancellationToken.None);
        foreach (var refused in report.Refused)
        {
            log.Warning("Photo refused {Photo}: {Reason}", refused.Id, refused.Reason);
        }

        log.Information(
            "Photos given back: {GivenBack}; refused: {Refused}; no longer needed (in place already, or taken off): {Skipped}",
            report.GivenBack.Count, report.Refused.Count, report.Skipped.Count);
        foreach (var id in report.StillMissing.Take(20))
        {
            log.Information("Still missing photo {Photo}", id);
        }

        log.Information("Photos in use with no folder now: {Count}", report.StillMissing.Count);
        if (report.Stopped is not null)
        {
            log.Error("The photos' stream ended early: {Reason}; the photos given back before it stay", report.Stopped);
            return 1;
        }

        return report.Refused.Count > 0 ? 1 : 0;
    }

    // `try-assistant <questions.json> <report.json>`: asks the configured model questions whose right pieces are
    // known, before a service or a model is chosen (ADR 0092). Run by scripts/assistant-trial.ps1, on the developer's
    // machine; it needs the assistant's settings alone, no database.
    if (args is ["try-assistant", var questions, var reportPath])
    {
        if (AssistantTrial.Missing(app.Services) is { } missing)
        {
            log.Error("The assistant cannot be tried: {Missing}", missing);
            return 1;
        }

        var report = await AssistantTrial.RunAsync(app.Services, questions, reportPath, CancellationToken.None);
        log.Information(
            "{Model}: {Right} of {Questions} right, {NotFirst} right but not first, {Wrong} wrong, {Missed} missed, {MadeUp} answered though the how-to holds nothing, {Failed} failed",
            report.Model, report.Count(TrialVerdict.Right), report.Questions, report.Count(TrialVerdict.NotFirst),
            report.Count(TrialVerdict.Wrong), report.Count(TrialVerdict.Missed), report.Count(TrialVerdict.MadeUp),
            report.Count(TrialVerdict.Failed));
        log.Information(
            "{InputTokens} tokens in and {OutputTokens} out; the slowest took {Slowest} seconds",
            report.Results.Sum(result => result.InputTokens ?? 0), report.Results.Sum(result => result.OutputTokens ?? 0),
            report.Results.Select(result => result.Seconds).DefaultIfEmpty().Max());
        return report.Results.All(result => result.Verdict == TrialVerdict.Failed) ? 1 : 0;
    }

    // First, so everything after it sees the client's IP and scheme, not the proxy's (ADR 0008).
    app.UseForwardedHeaders();

    // Outermost of the rest, so the logged status is the one the caller really received.
    app.UseRequestLogging();
    // Before the error handler, so its answers carry the header too (ADR 0025).
    app.UseNoStore();
    app.UseStoreCaching();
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
