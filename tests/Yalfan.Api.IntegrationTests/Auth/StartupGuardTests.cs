using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Yalfan.Infrastructure;
using Yalfan.Infrastructure.Identity;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests.Auth;

/// <summary>
/// Settings that would make login unsafe stop the API from starting. Program.cs catches the
/// start failure and logs it, so the host tests only see that the API did not start; the
/// options tests check which rule refused it.
/// </summary>
public sealed class StartupGuardTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void The_api_does_not_start_in_production_with_the_log_sms_provider()
    {
        using var production = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

        Assert.ThrowsAny<Exception>(() => production.CreateClient());
    }

    [Fact]
    public void The_api_does_not_start_with_a_short_signing_key()
    {
        using var weakKey = factory.WithWebHostBuilder(builder => builder.UseSetting("Jwt:SigningKey", "too-short"));

        Assert.ThrowsAny<Exception>(() => weakKey.CreateClient());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void The_log_sms_provider_is_refused_outside_development_and_testing_without_an_end_date(string environment)
    {
        using var services = Infrastructure(environment, new() { ["Sms:Provider"] = SmsProviders.Log });

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<SmsOptions>>().Value);
        Assert.Contains("needs Sms:LogUntil", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_log_sms_provider_is_refused_on_the_server_with_an_empty_end_date()
    {
        // What compose sends when SMS_LOG_UNTIL is not set in the server's .env.
        using var services = Infrastructure("Production", new()
        {
            ["Sms:Provider"] = SmsProviders.Log,
            ["Sms:LogUntil"] = string.Empty,
        });

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<SmsOptions>>().Value);
        Assert.Contains("needs Sms:LogUntil", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(30 * 24 * 60)]
    public void On_the_server_the_log_sms_provider_is_allowed_until_an_end_date_at_most_30_days_ahead(int minutesAhead)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));
        using var services = Infrastructure("Production", LogUntil(time.GetUtcNow().AddMinutes(minutesAhead)), time);

        Assert.Equal(SmsProviders.Log, services.GetRequiredService<IOptions<SmsOptions>>().Value.Provider);
    }

    [Theory]
    [InlineData(0, "has passed")]
    [InlineData(-24 * 60, "has passed")]
    [InlineData((30 * 24 * 60) + 1, "more than 30 days ahead")]
    public void On_the_server_the_log_sms_provider_is_refused_with_an_end_date_passed_or_too_far(int minutesAhead, string reason)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));
        using var services = Infrastructure("Production", LogUntil(time.GetUtcNow().AddMinutes(minutesAhead)), time);

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<SmsOptions>>().Value);
        Assert.Contains(reason, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void The_log_sms_provider_is_allowed_in_development_and_testing(string environment)
    {
        using var services = Infrastructure(environment, new() { ["Sms:Provider"] = SmsProviders.Log });

        Assert.Equal(SmsProviders.Log, services.GetRequiredService<IOptions<SmsOptions>>().Value.Provider);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void Kavenegar_with_its_key_and_the_three_hosts_is_allowed(string environment)
    {
        using var services = Infrastructure(environment, Kavenegar([]));

        Assert.Equal(SmsProviders.Kavenegar, services.GetRequiredService<IOptions<SmsOptions>>().Value.Provider);
    }

    [Theory]
    [InlineData("Sms:Kavenegar:ApiKey", "", "Sms:Kavenegar:ApiKey is not set")]
    [InlineData("Sms:Kavenegar:ApiKey", "two words", "Sms:Kavenegar:ApiKey is not set")]
    [InlineData("Sms:PanelHost", "", "Sms:PanelHost must be the panel's host name")]
    [InlineData("Sms:PanelHost", "https://panel.yalfan.ir", "Sms:PanelHost must be the panel's host name")]
    [InlineData("Sms:PanelHost", "panel.yalfan.ir:443", "Sms:PanelHost must be the panel's host name")]
    [InlineData("Sms:PanelHost", "panel.yalfan.co.ir", "the login code would not fit in one SMS")]
    [InlineData("Sms:AppHost", "", "Sms:AppHost must be the app's host name")]
    [InlineData("Sms:AppHost", "https://app.yalfan.ir", "Sms:AppHost must be the app's host name")]
    [InlineData("Sms:AppHost", "app.yalfan.ir:443", "Sms:AppHost must be the app's host name")]
    [InlineData("Sms:AppHost", "contractors.yalfan.ir", "Sms:AppHost is too long")]
    [InlineData("Sms:StoreHost", "", "Sms:StoreHost must be the store's host name")]
    [InlineData("Sms:StoreHost", "https://yalfan.ir", "Sms:StoreHost must be the store's host name")]
    [InlineData("Sms:Kavenegar:Sender", "۲۰۰۰۶۶۰۱۱۰", "Sms:Kavenegar:Sender must be the line's number")]
    public void Kavenegar_without_what_it_needs_is_refused(string setting, string value, string message)
    {
        // Without them no login code could go out, and nobody could log in to fix it.
        using var services = Infrastructure("Production", Kavenegar(new() { [setting] = value }));

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<SmsOptions>>().Value);
        Assert.Contains(message, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_sms_provider_is_refused()
    {
        using var services = Infrastructure("Production", new() { ["Sms:Provider"] = "kavenegar" });

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<SmsOptions>>().Value);
        Assert.Contains("is not known", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Migrations_on_start_are_refused_outside_development_and_testing(string environment)
    {
        // They would need the table owner's password in the running API (ADR 0008).
        using var services = Infrastructure(environment, new() { ["Database:MigrateOnStartup"] = "true" });

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<DatabaseOptions>>().Value);
        Assert.Contains("Database:MigrateOnStartup is allowed only in Development and Testing", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void Migrations_on_start_are_allowed_in_development_and_testing(string environment)
    {
        using var services = Infrastructure(environment, new() { ["Database:MigrateOnStartup"] = "true" });

        Assert.True(services.GetRequiredService<IOptions<DatabaseOptions>>().Value.MigrateOnStartup);
    }

    [Fact]
    public void A_missing_sms_provider_is_refused()
    {
        using var services = Infrastructure("Development", []);

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<SmsOptions>>().Value);
        Assert.Contains("Sms:Provider is not set", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0123456789012345678901234567890")]
    public void A_signing_key_shorter_than_32_bytes_is_refused(string key)
    {
        using var services = Infrastructure("Development", new() { ["Jwt:SigningKey"] = key });

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<JwtOptions>>().Value);
        Assert.Contains("Jwt:SigningKey", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("StoreLogin:CodesPerHour")]
    [InlineData("StoreLogin:CodesPerDay")]
    public void A_store_that_may_send_no_login_code_is_refused(string setting)
    {
        using var services = Infrastructure("Production", new() { [setting] = "0" });

        Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IOptions<StoreLoginOptions>>().Value);
    }

    [Fact]
    public void The_api_does_not_start_without_an_iban_key()
    {
        using var noKey = factory.WithWebHostBuilder(builder => builder.UseSetting("Encryption:IbanKey", string.Empty));

        Assert.ThrowsAny<Exception>(() => noKey.CreateClient());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64 at all")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void An_iban_key_that_is_not_32_bytes_in_base64_is_refused(string key)
    {
        using var services = Infrastructure("Development", new() { ["Encryption:IbanKey"] = key });

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IOptions<EncryptionOptions>>().Value);
        Assert.Contains("Encryption:IbanKey", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_iban_key_of_32_bytes_in_base64_is_accepted()
    {
        var key = Convert.ToBase64String(new byte[EncryptionOptions.KeyBytes]);
        using var services = Infrastructure("Development", new() { ["Encryption:IbanKey"] = key });

        Assert.Equal(key, services.GetRequiredService<IOptions<EncryptionOptions>>().Value.IbanKey);
    }

    private static Dictionary<string, string?> Kavenegar(Dictionary<string, string?> overrides)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Sms:Provider"] = SmsProviders.Kavenegar,
            ["Sms:PanelHost"] = "panel.yalfan.ir",
            ["Sms:AppHost"] = "app.yalfan.ir",
            ["Sms:StoreHost"] = "yalfan.ir",
            ["Sms:Kavenegar:ApiKey"] = "a-key",
            ["Sms:Kavenegar:Sender"] = "2000660110",
        };
        foreach (var (key, value) in overrides)
        {
            settings[key] = value;
        }

        return settings;
    }

    private static Dictionary<string, string?> LogUntil(DateTimeOffset until) => new()
    {
        ["Sms:Provider"] = SmsProviders.Log,
        ["Sms:PanelHost"] = "panel.yalfan.ir",
        ["Sms:LogUntil"] = until.ToString("O", CultureInfo.InvariantCulture),
    };

    private static ServiceProvider Infrastructure(string environment, Dictionary<string, string?> settings, TimeProvider? time = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = environment });
        if (time is not null)
        {
            services.AddSingleton(time);
        }

        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider();
    }
}
