using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Notifications;
using Yalfan.Infrastructure;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>
/// The log provider on the server before the SMS line is active (ADR 0044 point 16): it writes the
/// code with the number masked until Sms:LogUntil, then writes no code and fails the send, even
/// while the API keeps running; and the outbox the Development page reads stays empty there.
/// </summary>
public sealed class LoggingSmsSenderTests
{
    private const string Code = "482913";

    private static readonly DateTimeOffset Until = new(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);

    private static readonly SmsMessage LoginCode = new(
        Yalfan.Domain.Common.MobileNumber.Create("09121234567").Value,
        SmsKinds.LoginCode,
        new Dictionary<string, string> { ["code"] = Code });

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Before_its_end_date_the_code_is_written_with_only_the_numbers_last_four_digits()
    {
        var logs = new CapturingLoggerProvider();
        var time = new FakeTimeProvider(Until.AddDays(-1));
        await using var services = Services(logs, time);

        var receipt = await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.True(receipt.IsAccepted);
        var line = Assert.Single(logs.Lines, line => line.Contains(Code, StringComparison.Ordinal));
        Assert.Contains("*******4567", line, StringComparison.Ordinal);
        Assert.Contains("@panel.yalfan.ir", line, StringComparison.Ordinal);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("09121234567", StringComparison.Ordinal));
    }

    [Fact]
    public async Task From_its_end_date_no_code_is_written_and_the_send_fails_without_a_restart()
    {
        var logs = new CapturingLoggerProvider();
        var time = new FakeTimeProvider(Until.AddMinutes(-1));
        await using var services = Services(logs, time);
        var sender = services.GetRequiredService<ISmsSender>();
        Assert.True((await sender.SendAsync(LoginCode, Cancel)).IsAccepted);

        time.Advance(TimeSpan.FromMinutes(1));
        var receipt = await sender.SendAsync(
            LoginCode with { Values = new Dictionary<string, string> { ["code"] = "771204" } }, Cancel);

        Assert.False(receipt.IsAccepted);
        Assert.Equal("closed", receipt.Failure);

        // A queued notice waits for Kavenegar's key, within its day (ADR 0054).
        Assert.True(receipt.Retryable);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("771204", StringComparison.Ordinal));
        Assert.Contains(logs.Lines, line => line.Contains("Error", StringComparison.Ordinal)
            && line.Contains("log provider closed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_first_code_asked_for_after_the_end_date_is_closed_even_when_the_api_started_before_it()
    {
        // The API started before the date, as the host does it, and nobody asked for a code until
        // after it: the first send must answer "closed", not throw because the options are read,
        // and validated, for the first time then (found by the review of 3.1c).
        var logs = new CapturingLoggerProvider();
        var time = new FakeTimeProvider(Until.AddMinutes(-1));
        await using var services = Services(logs, time);
        // What ValidateOnStart does for these options when the host starts (the others it would
        // also check are not set up here).
        _ = services.GetRequiredService<IOptionsMonitor<SmsOptions>>().CurrentValue;

        time.Advance(TimeSpan.FromMinutes(2));
        var receipt = await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.Equal("closed", receipt.Failure);
        Assert.DoesNotContain(logs.Lines, line => line.Contains(Code, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Each_message_gets_an_id_of_its_own_and_is_reported_delivered()
    {
        // So Development shows a queued message's whole path, to «delivered» (ADR 0054).
        await using var services = Services(new CapturingLoggerProvider(), new FakeTimeProvider(Until.AddDays(-1)));
        var sender = services.GetRequiredService<ISmsSender>();

        var first = await sender.SendAsync(LoginCode, Cancel);
        var second = await sender.SendAsync(LoginCode, Cancel);
        var reports = await sender.CheckAsync([first.ProviderMessageId!, second.ProviderMessageId!], Cancel);

        Assert.NotNull(first.ProviderMessageId);
        Assert.NotEqual(first.ProviderMessageId, second.ProviderMessageId);
        Assert.Equal(SmsProviders.Log, sender.Name);
        Assert.All(reports, report => Assert.Equal(SmsDelivery.Delivered, report.Delivery));
        Assert.Equal([first.ProviderMessageId, second.ProviderMessageId], reports.Select(report => report.ProviderMessageId));
        Assert.All(reports, report => Assert.Equal(LoggingSmsSender.DeliveredCode, report.Code));
    }

    [Fact]
    public async Task On_the_server_the_outbox_keeps_nothing_for_a_page_to_show()
    {
        await using var services = Services(new CapturingLoggerProvider(), new FakeTimeProvider(Until.AddDays(-1)));

        await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.Null(services.GetRequiredService<ISmsOutbox>().Last(LoginCode.To, SmsKinds.LoginCode));
    }

    private static ServiceProvider Services(CapturingLoggerProvider logs, TimeProvider time)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Sms:Provider"] = SmsProviders.Log,
            ["Sms:PanelHost"] = "panel.yalfan.ir",
            ["Sms:LogUntil"] = Until.ToString("O", CultureInfo.InvariantCulture),
        };
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = "Production" });
        services.AddSingleton(time);
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return services.BuildServiceProvider();
    }
}
