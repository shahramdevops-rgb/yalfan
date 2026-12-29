using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Auth;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Store;

/// <summary>
/// The ceiling on the codes the store sends, everybody's together (ADR 0099): each is a paid SMS, and anyone may have one sent to
/// any number. In a class of its own, since the codes of every other test would count.
/// </summary>
public sealed class StoreCodeLimitTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_store_sends_so_many_codes_an_hour_and_a_day_even_when_all_are_asked_for_at_once()
    {
        await using var api = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("StoreLogin:CodesPerHour", "4");
            builder.UseSetting("StoreLogin:CodesPerDay", "6");
        });
        using var client = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        Assert.Equal(4, await SentOfAsync(client, 20));

        // The workshop's own people are not held back by what is tried at the store.
        var staff = await factory.CreateUserAsync(Role.Operator);
        Assert.Equal(HttpStatusCode.OK, (await client.RequestCode(staff)).StatusCode);
        Assert.Equal(1, await CodesOfAsync(staff));

        factory.Time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(2, await SentOfAsync(client, 20));

        factory.Time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(0, await SentOfAsync(client, 3));

        factory.Time.Advance(TimeSpan.FromHours(23));
        Assert.Equal(4, await SentOfAsync(client, 5));
    }

    /// <summary>The codes made for this number, as saved: this host sends them a moment later, by itself.</summary>
    private async Task<int> CodesOfAsync(string mobile)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var number = MobileNumber.Create(mobile).Value;
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .OtpCodes.CountAsync(code => code.MobileNumber == number, Cancel);
    }

    /// <summary>So many people, each with a number of his own, ask at the same moment; how many are sent a code.</summary>
    private static async Task<int> SentOfAsync(HttpClient client, int people)
    {
        var answers = await Task.WhenAll(Enumerable.Range(0, people).Select(_ =>
            client.PostAsJsonAsync("/customer/auth/otp", new { mobileNumber = ApiFactory.NextMobile() }, Cancel)));

        Assert.All(answers, answer => Assert.True(
            answer.StatusCode is HttpStatusCode.OK or HttpStatusCode.UnprocessableEntity, $"{answer.StatusCode}"));
        return answers.Count(answer => answer.StatusCode == HttpStatusCode.OK);
    }
}
