using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.App.AppApi;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.App;

/// <summary>
/// Who reaches the contractor's routes (ADR 0047): only an active contractor, checked on every
/// request, so one switched off is cut while his token still lives; never staff, never anyone
/// without a login; and no answer is kept by the phone's browser.
/// </summary>
public sealed class AppAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task A_contractor_switched_off_is_cut_at_once_while_his_token_still_lives()
    {
        using var office = await factory.CreateClientAsAsync(Role.Manager);
        using var ali = await factory.NewAppContractorAsync(office);
        var workOrder = await office.IssueWorkOrderAsync(10, 50_000, ali.Id);
        string[] routes = [WorkOrders, $"{WorkOrders}/{workOrder}", Account];
        foreach (var route in routes)
        {
            Assert.Equal(HttpStatusCode.OK, (await ali.App.GetAsync(route, Cancel)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await office.PostAsync($"{ContractorApi.Contractors}/{ali.Id}/deactivate", null, Cancel)).StatusCode);

        // The same ten-minute token, still valid as a token: the contractor behind it is not.
        foreach (var route in routes)
        {
            var refused = await ali.App.GetAsync(route, Cancel);
            Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
            Assert.Equal("identity.contractor_inactive", await refused.ErrorCode());
        }
    }

    [Theory]
    [InlineData("update users set is_active = false where contractor_id = @contractor")]
    [InlineData("update contractors set is_active = false where id = @contractor")]
    public async Task Either_flag_switched_off_alone_refuses_him(string switchOff)
    {
        // The account follows the profile (ADR 0046 point 4), so the office's switch turns both;
        // each is changed alone here, as the two falling out of step would leave them (ADR 0047 point 2).
        using var office = await factory.CreateClientAsAsync(Role.Manager);
        using var ali = await factory.NewAppContractorAsync(office);
        Assert.Equal(HttpStatusCode.OK, (await ali.App.GetAsync(Account, Cancel)).StatusCode);

        await ExecuteAsync(switchOff, ali.Id);

        var refused = await ali.App.GetAsync(Account, Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal("identity.contractor_inactive", await refused.ErrorCode());
    }

    [Fact]
    public async Task Staff_and_anyone_without_a_login_reach_no_app_route()
    {
        using var owner = await factory.CreateClientAsAsync(Role.Owner);
        using var ali = await factory.NewAppContractorAsync(owner);
        var workOrder = await owner.IssueWorkOrderAsync(10, 50_000, ali.Id);

        foreach (var route in new[] { WorkOrders, $"{WorkOrders}/{workOrder}", Account })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(route, Cancel)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await _anonymous.GetAsync(route, Cancel)).StatusCode);
        }
    }

    [Fact]
    public async Task Every_app_answer_tells_the_browser_to_keep_no_copy()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var mobile = ApiFactory.NextMobile();
        await office.CreateContractorAsync(mobileNumber: mobile);

        // The login itself, whose answer holds the access token (found while planning 10.3).
        var code = await _anonymous.RequestAppCode(mobile);
        var login = await _anonymous.AppLogin(mobile, factory.Sms.LastCodeFor(mobile, Application.Common.Sms.SmsKinds.AppLoginCode));
        using var ali = await factory.NewAppContractorAsync(office);
        var read = await ali.App.GetAsync(Account, Cancel);
        var notFound = await ali.App.GetAsync($"{WorkOrders}/{Guid.CreateVersion7()}", Cancel);
        var anonymous = await _anonymous.GetAsync(Account, Cancel);

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.Unauthorized],
            new[] { code, login, read, notFound, anonymous }.Select(response => response.StatusCode));
        Assert.All(new[] { code, login, read, notFound, anonymous }, response => Assert.True(response.Headers.CacheControl?.NoStore));
    }

    /// <summary>Runs a statement as the table owner, as a step that skips the application would.</summary>
    private async Task ExecuteAsync(string sql, Guid contractor)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("contractor", contractor);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Cancel));
    }
}
