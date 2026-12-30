using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Yalfan.Application.Assistant;
using Yalfan.Application.Catalog;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Security;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Application.Ledger;
using Yalfan.Application.Notifications;
using Yalfan.Application.Production;
using Yalfan.Application.Sales;
using Yalfan.Infrastructure.Assistant;
using Yalfan.Infrastructure.Catalog;
using Yalfan.Infrastructure.Identity;
using Yalfan.Infrastructure.Ledger;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using Yalfan.Infrastructure.Persistence.Interceptors;
using Yalfan.Infrastructure.Production;
using Yalfan.Infrastructure.Sales;
using Yalfan.Infrastructure.Sms;
using Yalfan.Infrastructure.Time;

namespace Yalfan.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Name of the health check that asks the database whether it can be reached.</summary>
    public const string DatabaseHealthCheckName = "database";

    /// <summary>
    /// Registers the Infrastructure layer: the implementations of the Application interfaces
    /// (persistence, identity, SMS, payments, jobs).
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddPersistence(configuration);
        services.AddIdentity(configuration);
        services.AddSms(configuration);
        services.AddPhotos(configuration);
        services.AddAssistant(configuration);

        // Tests replace TimeProvider to set the time; everything else reads IClock.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();

        return services;
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        // The connection string is read when the first DbContext is created, not here, so that
        // tests can replace the configuration after the services are registered.
        services.AddDbContext<AppDbContext>((provider, options) => options
            .UseNpgsql(configuration.GetConnectionString(DatabaseOptions.ConnectionStringName))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(provider.GetRequiredService<AuditInterceptor>()));
        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IProductNumbers, ProductNumberSequence>();
        services.AddScoped<IStoreNumbers, StoreNumberSequences>();
        services.AddScoped<IProductionOrderNumbers, ProductionOrderNumberSequence>();
        services.AddScoped<IWorkOrderNumbers, WorkOrderNumberSequence>();
        services.AddScoped<ISettlementNumbers, SettlementNumberSequence>();
        services.AddScoped<ISalesOrderNumbers, SalesOrderNumberSequence>();
        services.AddScoped<IMoneyAccountTurns, MoneyAccountTurns>();

        // One audit interceptor per DbContext: it holds the entries of the save in progress.
        services.AddScoped<AuditInterceptor>();

        // Outside an HTTP request (start-up, jobs) nobody is logged in: the audit says "system".
        // The Api registers the real, token-based ICurrentUser after this, and the session-based ICurrentCustomer.
        services.TryAddScoped<ICurrentUser, NoCurrentUser>();
        services.TryAddScoped<ICurrentCustomer, NoCurrentCustomer>();

        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<DatabaseOptions>, DatabaseOptionsValidator>();

        // IBANs are stored encrypted (ADR 0019); without a usable key the API refuses to start.
        services.AddOptions<EncryptionOptions>()
            .Bind(configuration.GetSection(EncryptionOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<EncryptionOptions>, EncryptionOptionsValidator>();

        // Bound here without the validator, so design-time tools (dotnet ef) can create the
        // DbContext without the key; the running API is stopped by the validator above instead.
        services.AddSingleton(_ => new IbanCipher(
            configuration.GetSection(EncryptionOptions.SectionName).Get<EncryptionOptions>() ?? new EncryptionOptions()));

        // Hosted services start in registration order: the schema first, then the check that the
        // API cannot change it (ADR 0008), then the first owner.
        services.AddHostedService<DatabaseMigrator>();
        services.AddHostedService<DatabaseUserGuard>();
        services.AddHostedService<OwnerSeeder>();

        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>(DatabaseHealthCheckName);
    }

    private static void AddPhotos(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<PhotoOptions>()
            .Bind(configuration.GetSection(PhotoOptions.SectionName))
            .Validate(
                photos => !string.IsNullOrWhiteSpace(photos.Directory),
                "Photos:Directory is not set: the bags' photos have nowhere to be kept (ADR 0067).")
            .ValidateOnStart();
        services.AddSingleton<IPhotoFiles, PhotoFiles>();

        // The folders a stopped server left with no row, removed once a day (ADR 0083); started after
        // the migrator, so the photos' table is there.
        services.AddScoped<PhotoSweep>();
        services.AddHostedService<PhotoSweeper>();
    }

    private static void AddAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        // Not validated at start, as the others are: what is wrong turns the assistant off (AssistantOptions.Missing).
        services.AddOptions<AssistantOptions>()
            .Bind(configuration.GetSection(AssistantOptions.SectionName));
        services.AddSingleton(provider => new AssistantLimits(
            provider.GetRequiredService<IOptions<AssistantOptions>>().Value.QuestionsPerDay));

        // The key is in every request's headers: the client factory's own logging is removed, as Kavenegar's is.
        services.AddHttpClient<IAssistantModel, OpenAiCompatibleModel>(client =>
            {
                client.Timeout = OpenAiCompatibleModel.Timeout;
                client.MaxResponseContentBufferSize = OpenAiCompatibleModel.LargestAnswer;
            })
            .RemoveAllLoggers();

        // Started after the migrator, so the questions' table is there.
        services.AddHostedService<AssistantKeeper>();
    }

    private static void AddIdentity(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                jwt => Encoding.UTF8.GetByteCount(jwt.SigningKey) >= JwtOptions.MinimumKeyBytes,
                $"Jwt:SigningKey must be at least {JwtOptions.MinimumKeyBytes} bytes. Set it with user-secrets or Jwt__SigningKey.")
            .ValidateOnStart();

        // The old single-owner setting would now be ignored, and a new database would have no
        // owner at all, so it stops the start with the name of its replacement.
        services.AddOptions<OwnerAccountsOptions>()
            .Bind(configuration.GetSection(OwnerAccountsOptions.SectionName))
            .Validate(
                _ => !configuration.GetSection("Identity:SeedOwner").GetChildren().Any(setting => !string.IsNullOrWhiteSpace(setting.Value)),
                "Identity:SeedOwner was replaced by Identity:Owners (ADR 0026): set Identity:Owners:0:FullName and Identity:Owners:0:MobileNumbers:0 instead.")
            .ValidateOnStart();

        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        services.AddOptions<StoreLoginOptions>()
            .Bind(configuration.GetSection(StoreLoginOptions.SectionName))
            .Validate(
                store => store.CodesPerHour > 0 && store.CodesPerDay > 0,
                "StoreLogin: both limits must be greater than zero, or no customer could log in.")
            .ValidateOnStart();
        services.AddSingleton(provider =>
        {
            var store = provider.GetRequiredService<IOptions<StoreLoginOptions>>().Value;
            return new StoreCodeLimits(store.CodesPerHour, store.CodesPerDay);
        });
    }

    private static void AddSms(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SmsOptions>()
            .Bind(configuration.GetSection(SmsOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SmsOptions>, SmsOptionsValidator>();

        // The validator allows the log provider in Development and Testing, and on the server only
        // until Sms:LogUntil (ADR 0044 point 16). It keeps what it would have sent: the Development
        // login page reads that outbox (ADR 0012), and nothing outside Development and Testing can.
        services.AddSingleton<LoggingSmsSender>();

        // Kavenegar's API key is part of every request's address, and the client factory's own
        // logging writes the address: removed, so the key never reaches a log (ADR 0044).
        services.AddHttpClient<KavenegarSmsSender>(client =>
            {
                client.BaseAddress = KavenegarSmsSender.BaseAddress;
                client.Timeout = KavenegarSmsSender.Timeout;
            })
            .RemoveAllLoggers();

        // The provider is chosen when it is first asked for, not here, because tests set
        // Sms:Provider after the services are registered. Reading the options validates them,
        // so an unknown provider or the log provider in production never falls through to Log.
        // Everything reads them through IOptionsMonitor, whose copy is the one ValidateOnStart
        // checked: IOptions keeps a copy of its own, validated again on its first read, which
        // after Sms:LogUntil would throw at the first login instead of answering "closed"
        // (found by the review of 3.1c).
        services.AddTransient<ISmsSender>(provider => UsesKavenegar(provider)
            ? provider.GetRequiredService<KavenegarSmsSender>()
            : provider.GetRequiredService<LoggingSmsSender>());
        services.AddTransient<ISmsOutbox>(provider => UsesKavenegar(provider) || !InDevelopmentOrTesting(provider)
            ? EmptySmsOutbox.Instance
            : provider.GetRequiredService<LoggingSmsSender>());

        // The two background senders (ADR 0054), started after the migrator: the login codes from
        // memory, as they come; the queued business messages, and every message's delivery, from
        // the database in a round every few seconds. One instance each, so the tests can run a
        // round of the same worker.
        services.AddSingleton<LoginCodeSender>();
        services.AddSingleton<ILoginCodeSender>(provider => provider.GetRequiredService<LoginCodeSender>());
        services.AddHostedService<LoginCodeDispatcher>();
        services.AddSingleton<SmsQueueDispatcher>();
        services.AddHostedService(provider => provider.GetRequiredService<SmsQueueDispatcher>());

        // The owner's list of messages words each one again (ADR 0055).
        services.AddSingleton<ISmsWords, SmsWords>();

        // The day's late messages (task 10.5b, ADR 0057): the summary's numbers from the settings,
        // never the repository; a number that is not a mobile stops the start, since it would
        // otherwise never get a summary and nobody would notice. The worker asks every minute.
        services.AddOptions<LateNoticeOptions>()
            .Bind(configuration.GetSection(LateNoticeOptions.SectionName))
            .Validate(
                late => late.SummaryNumbers() is not null,
                "LateNotices:SummaryTo: a number is not an Iranian mobile number (numbers are separated by commas).")
            .ValidateOnStart();
        services.AddSingleton(provider => new LateSummaryRecipients(
            provider.GetRequiredService<IOptions<LateNoticeOptions>>().Value.SummaryNumbers()!));
        services.AddHostedService<LateNoticeDispatcher>();
    }

    private static bool UsesKavenegar(IServiceProvider provider) =>
        provider.GetRequiredService<IOptionsMonitor<SmsOptions>>().CurrentValue.Provider == SmsProviders.Kavenegar;

    // The route that shows the kept code exists only in Development; with the log provider on the
    // server the outbox stays empty all the same, so a route mapped by mistake would show nothing.
    private static bool InDevelopmentOrTesting(IServiceProvider provider)
    {
        var environment = provider.GetRequiredService<IHostEnvironment>();
        return environment.IsDevelopment() || environment.IsEnvironment("Testing");
    }
}
