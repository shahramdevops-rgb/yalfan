using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>
/// The late messages' tests move the clock by the workshop's days and hours (ADR 0057). The clock
/// only moves forward and a class shares one database, so each test starts on a day no other test
/// has reached, and a day's run is always that test's own.
/// </summary>
internal static class LateNoticeHelpers
{
    public const long CardRate = 120_000;

    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");

    /// <summary>The workshop's day now.</summary>
    public static DateOnly Today(this ApiFactory factory) => factory.Services.GetRequiredService<IClock>().Today;

    /// <summary>Moves the clock on to the workshop's next day, at this time in Tehran.</summary>
    public static void NextDayAt(this ApiFactory factory, int hour, int minute = 0) =>
        factory.MoveTo(factory.Today().AddDays(1), hour, minute);

    /// <summary>Moves the clock on to this time in Tehran, later the same day.</summary>
    public static void TodayAt(this ApiFactory factory, int hour, int minute = 0) =>
        factory.MoveTo(factory.Today(), hour, minute);

    /// <summary>A new contractor with a mobile of his own.</summary>
    public static async Task<(Guid Id, string Mobile)> ContractorAsync(this HttpClient client)
    {
        var mobile = ApiFactory.NextMobile();
        var contractor = await client.CreateContractorAsync(mobileNumber: mobile);
        return (contractor.Id(), mobile);
    }

    /// <summary>A work order's number, as its message carries it.</summary>
    public static async Task<string> NumberAsync(this HttpClient client, Guid workOrder) =>
        (await client.GetWorkOrderAsync(workOrder)).GetProperty("number").GetInt32().ToString(CultureInfo.InvariantCulture);

    /// <summary>Turns a group of messages on or off, as the owner.</summary>
    public static async Task TurnAsync(this HttpClient owner, string group, bool on)
    {
        var response = await owner.PostAsync($"/panel/sms/groups/{group}/{(on ? "on" : "off")}", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>The values of every message of this kind queued to this mobile, in their order, each as one line by key.</summary>
    public static async Task<List<string>> QueuedAsync(this ApiFactory factory, string mobile, string kind)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var number = MobileNumber.Create(mobile).Value;
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().SentSms.AsNoTracking()
            .Where(row => row.MobileNumber == number && row.Kind == kind)
            .OrderBy(row => row.QueuedAt)
            .ToListAsync(Cancel);
        return [.. rows.Select(row => Flat(row.Values!))];
    }

    /// <summary>Values as one line by key, so two messages compare as text.</summary>
    public static string Values(params (string Key, string Value)[] values) =>
        Flat(values.ToDictionary(value => value.Key, value => value.Value));

    private static string Flat(IReadOnlyDictionary<string, string> values) =>
        string.Join(", ", values.OrderBy(value => value.Key, StringComparer.Ordinal).Select(value => $"{value.Key}={value.Value}"));

    private static void MoveTo(this ApiFactory factory, DateOnly day, int hour, int minute)
    {
        var local = day.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Unspecified);
        factory.Time.SetUtcNow(new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Tehran), TimeSpan.Zero));
    }
}
