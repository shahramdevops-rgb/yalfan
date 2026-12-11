using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Notifications;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Sms;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Sms.LateNoticeHelpers;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>
/// The day's summary of the late work orders (task 10.5b, ADR 0057): once a day at 09:00, only
/// when a work order is late, the count of every one late today, to each number of
/// <c>LateNotices:SummaryTo</c> that an active staff user logs in with (the developer, 1405/09/21:
/// the owner's one number for now). The roadmap's check: one summary a day only when one is late.
/// One test on a database of its own, since the count is of every late work order in it. The test
/// API's numbers are the seeded owner's first, <see cref="ApiFactory.LateSummaryStaffMobile"/> and
/// <see cref="ApiFactory.LateSummaryStrangerMobile"/>.
/// </summary>
public sealed class LateSummaryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_summary_goes_once_a_day_only_while_a_work_order_is_late_to_the_numbers_of_active_staff_only()
    {
        factory.NextDayAt(8);
        await factory.CreateUserAsync(Role.Manager, ApiFactory.LateSummaryStaffMobile);
        var managerNotListed = await factory.CreateUserAsync(Role.Manager);

        // Nothing late: no summary.
        factory.NextDayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());
        Assert.Empty(await SummariesAsync(ApiFactory.SeededOwnerMobile));

        Guid backSoon, cancelledLater;
        using (var client = await factory.CreateClientAsAsync(Role.Manager))
        {
            backSoon = await client.IssueWorkOrderAsync(10, CardRate, dueOn: factory.Today());
            cancelledLater = await client.IssueWorkOrderAsync(20, CardRate, dueOn: factory.Today());
        }

        // Two late: one summary each to the owner's number and the manager's, with both counted;
        // none to a number nobody has or to a manager not in the settings.
        factory.NextDayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());
        Assert.False(await factory.RunLateNoticesAsync());
        await factory.RunSmsRoundAsync();
        Assert.Equal([Values(("count", "2"))], await SummariesAsync(ApiFactory.SeededOwnerMobile));
        Assert.Equal([Values(("count", "2"))], await SummariesAsync(ApiFactory.LateSummaryStaffMobile));
        Assert.Empty(await SummariesAsync(ApiFactory.LateSummaryStrangerMobile));
        Assert.Empty(await SummariesAsync(managerNotListed));
        Assert.Equal(2, await LateCountOfAsync(factory.Today()));

        // A manager who left keeps his number in the settings and gets nothing; the owner still does,
        // every day while they are late.
        await factory.DeactivateAsync(ApiFactory.LateSummaryStaffMobile);
        factory.NextDayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());
        await factory.RunSmsRoundAsync();
        Assert.Equal(2, (await SummariesAsync(ApiFactory.SeededOwnerMobile)).Count);
        Assert.Single(await SummariesAsync(ApiFactory.LateSummaryStaffMobile));

        // Both put right: the next day nothing is late, and no summary goes.
        using (var client = await factory.CreateClientAsAsync(Role.Manager))
        {
            await client.RecordDeliveryAsync(backSoon, 1, accepted: 10);
            await client.CancelWorkOrderAsync(cancelledLater, 1);
        }

        factory.NextDayAt(9);
        Assert.True(await factory.RunLateNoticesAsync());
        Assert.Equal(2, (await SummariesAsync(ApiFactory.SeededOwnerMobile)).Count);
        Assert.Equal(0, await LateCountOfAsync(factory.Today()));

        // Each sent by the queue's round after its day's run, a few seconds later in the real API.
        Assert.Equal(2, factory.Sms.SentTo(ApiFactory.SeededOwnerMobile).Count(message => message.Kind == SmsKinds.LateSummary));
        Assert.Single(factory.Sms.SentTo(ApiFactory.LateSummaryStaffMobile), message => message.Kind == SmsKinds.LateSummary);
    }

    [Fact]
    public void The_summary_s_numbers_are_read_by_commas_and_none_sends_it_to_nobody()
    {
        Assert.Equal(["09120000007", "09120000006"], Numbers(" 09120000007 ,09120000006, "));
        Assert.Empty(Numbers(string.Empty));
        Assert.Empty(Numbers(null));
    }

    [Fact]
    public void A_summary_number_that_is_not_a_mobile_stops_the_start()
    {
        using var services = Infrastructure("09120000007,0912000000");

        var exception = Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<LateSummaryRecipients>());
        Assert.Contains("LateNotices:SummaryTo", exception.Message, StringComparison.Ordinal);
    }

    private static List<string> Numbers(string? summaryTo)
    {
        using var services = Infrastructure(summaryTo);
        return [.. services.GetRequiredService<LateSummaryRecipients>().Numbers.Select(number => number.Value)];
    }

    private static ServiceProvider Infrastructure(string? summaryTo)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["LateNotices:SummaryTo"] = summaryTo })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = "Testing" });
        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider();
    }

    private Task<List<string>> SummariesAsync(string mobile) => factory.QueuedAsync(mobile, SmsKinds.LateSummary);

    private async Task<int> LateCountOfAsync(DateOnly day)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().LateNoticeDays.AsNoTracking()
            .Where(run => run.Day == day)
            .Select(run => run.LateCount)
            .SingleAsync(Cancel);
    }
}
