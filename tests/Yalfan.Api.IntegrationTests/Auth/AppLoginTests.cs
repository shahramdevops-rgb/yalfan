using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Auth;

/// <summary>
/// A contractor logs in to the app at <c>/app/auth</c> with the mobile on his profile (ADR 0046):
/// the same code rules as the panel's (ADR 0012), a door that opens for nobody else, and sessions
/// of 30 days from the last renewal. Cookies are handled by hand, to replay old tokens and to send
/// one door's token to the other.
/// </summary>
public sealed class AppLoginTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task A_contractor_logs_in_with_the_mobile_on_his_profile()
    {
        var (_, mobile) = await NewContractorAsync("علی کریمی");

        var asked = await _client.RequestAppCode(mobile);

        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        var countdown = await asked.Body();
        Assert.Equal(120, countdown.GetProperty("expiresInSeconds").GetInt32());
        Assert.Equal(120, countdown.GetProperty("resendAfterSeconds").GetInt32());

        // The app's own kind of code, worded with the app's host; nothing from the panel's door.
        Assert.Equal(1, factory.Sms.CountFor(mobile, SmsKinds.AppLoginCode));
        Assert.Equal(0, factory.Sms.CountFor(mobile));

        var login = await _client.AppLogin(mobile, factory.Sms.LastCodeFor(mobile, SmsKinds.AppLoginCode));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Body();
        Assert.Equal("contractor", body.GetProperty("user").GetProperty("role").GetString());
        Assert.Equal("علی کریمی", body.GetProperty("user").GetProperty("fullName").GetString());
        Assert.False(body.TryGetProperty("refreshToken", out _));

        // The app's own cookie, locked down and sent only to the app's auth routes.
        var cookie = login.AppRefreshSetCookie()!.ToLowerInvariant();
        Assert.Contains("httponly", cookie, StringComparison.Ordinal);
        Assert.Contains("secure", cookie, StringComparison.Ordinal);
        Assert.Contains("samesite=strict", cookie, StringComparison.Ordinal);
        Assert.Contains("path=/app/auth", cookie, StringComparison.Ordinal);
        Assert.Null(login.RefreshSetCookie());

        var me = await GetAsync("/app/auth/me", AccessToken(body));
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(body.GetProperty("user").GetProperty("id").GetGuid(), (await me.Body()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_stranger_a_staff_number_and_a_switched_off_contractor_get_the_same_answers_and_no_sms()
    {
        var (_, contractorMobile) = await NewContractorAsync();
        var expected = (await (await _client.RequestAppCode(contractorMobile)).Body()).GetRawText();

        var stranger = ApiFactory.NextMobile();
        var staff = await factory.CreateUserAsync(Role.Manager);
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (offId, offMobile) = await NewContractorAsync(office: office);
        await office.PostAsync($"{ContractorApi.Contractors}/{offId}/deactivate", null, Cancel);

        foreach (var mobile in new[] { stranger, staff, offMobile })
        {
            var answer = await _client.RequestAppCode(mobile);

            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            Assert.Equal(expected, (await answer.Body()).GetRawText());
            Assert.Equal(0, factory.Sms.AllCountFor(mobile));
        }

        // Logging in, each gets what a contractor who was sent no code gets (ADR 0046 point 8).
        var (_, sentNone) = await NewContractorAsync();
        foreach (var mobile in new[] { stranger, staff, offMobile, sentNone })
        {
            var login = await _client.AppLogin(mobile, "123456");

            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
            Assert.Equal("identity.otp_expired", await login.ErrorCode());
        }
    }

    [Fact]
    public async Task A_contractors_number_gets_no_code_and_no_session_at_the_panel()
    {
        var (_, mobile) = await NewContractorAsync();

        var asked = await _client.RequestCode(mobile);
        var login = await _client.Login(mobile, "123456");

        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        Assert.Equal(0, factory.Sms.AllCountFor(mobile));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal("identity.otp_expired", await login.ErrorCode());
    }

    [Fact]
    public async Task One_number_of_a_staff_user_and_a_contractor_opens_each_door_to_its_own_account()
    {
        // ADR 0020: numbers are not unique across staff and contractors; each door finds its own.
        var mobile = await factory.CreateUserAsync(Role.Manager);
        await NewContractorAsync(mobile: mobile);

        // Codes, waits and limits are per account, so asking at one door does not hold the other back.
        await _client.RequestCode(mobile);
        await _client.RequestAppCode(mobile);
        var panelCode = factory.Sms.LastCodeFor(mobile);
        var appCode = factory.Sms.LastCodeFor(mobile, SmsKinds.AppLoginCode);

        // A code works only at the door that sent it.
        if (panelCode != appCode)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.AppLogin(mobile, panelCode)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.Login(mobile, appCode)).StatusCode);
        }

        var panel = await (await _client.Login(mobile, panelCode)).Body();
        var app = await (await _client.AppLogin(mobile, appCode)).Body();

        Assert.Equal("manager", panel.GetProperty("user").GetProperty("role").GetString());
        Assert.Equal("contractor", app.GetProperty("user").GetProperty("role").GetString());
        Assert.NotEqual(panel.GetProperty("user").GetProperty("id").GetGuid(), app.GetProperty("user").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Asking_again_within_two_minutes_or_a_sixth_time_in_an_hour_sends_nothing()
    {
        var (_, mobile) = await NewContractorAsync();

        Assert.Equal(HttpStatusCode.OK, (await _client.RequestAppCode(mobile)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.RequestAppCode(mobile)).StatusCode);
        Assert.Equal(1, factory.Sms.CountFor(mobile, SmsKinds.AppLoginCode));

        // Four more, two minutes apart: five in the hour.
        for (var i = 0; i < 4; i++)
        {
            factory.Time.Advance(TimeSpan.FromMinutes(2));
            await _client.RequestAppCode(mobile);
        }

        Assert.Equal(5, factory.Sms.CountFor(mobile, SmsKinds.AppLoginCode));

        factory.Time.Advance(TimeSpan.FromMinutes(2));
        var sixth = await _client.RequestAppCode(mobile);

        Assert.Equal(HttpStatusCode.OK, sixth.StatusCode);
        Assert.Equal(5, factory.Sms.CountFor(mobile, SmsKinds.AppLoginCode));

        // An hour after the first, one more is allowed.
        factory.Time.Advance(TimeSpan.FromMinutes(51));
        await _client.RequestAppCode(mobile);
        Assert.Equal(6, factory.Sms.CountFor(mobile, SmsKinds.AppLoginCode));
    }

    [Fact]
    public async Task Five_wrong_tries_kill_the_code_so_the_right_one_no_longer_works()
    {
        var (_, mobile) = await NewContractorAsync();
        await _client.RequestAppCode(mobile);
        var code = factory.Sms.LastCodeFor(mobile, SmsKinds.AppLoginCode);
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < 5; i++)
        {
            var guess = await _client.AppLogin(mobile, wrong);
            Assert.Equal(HttpStatusCode.Unauthorized, guess.StatusCode);
            Assert.Equal("identity.otp_invalid", await guess.ErrorCode());
        }

        var right = await _client.AppLogin(mobile, code);

        Assert.Equal(HttpStatusCode.Unauthorized, right.StatusCode);
        Assert.Equal("identity.otp_expired", await right.ErrorCode());
    }

    [Fact]
    public async Task A_code_is_dead_after_two_minutes_and_after_its_one_use()
    {
        var (_, mobile) = await NewContractorAsync();
        await _client.RequestAppCode(mobile);
        var used = factory.Sms.LastCodeFor(mobile, SmsKinds.AppLoginCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.AppLogin(mobile, used)).StatusCode);

        var again = await _client.AppLogin(mobile, used);
        Assert.Equal("identity.otp_expired", await again.ErrorCode());

        factory.Time.Advance(TimeSpan.FromMinutes(2));
        await _client.RequestAppCode(mobile);
        var late = factory.Sms.LastCodeFor(mobile, SmsKinds.AppLoginCode);
        factory.Time.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal("identity.otp_expired", await (await _client.AppLogin(mobile, late)).ErrorCode());
    }

    [Fact]
    public async Task A_contractors_token_opens_no_panel_route_and_a_staff_token_no_app_route()
    {
        var (_, mobile) = await NewContractorAsync();
        var contractor = AccessToken(await (await AppLoginAsync(mobile)).Body());
        using var staff = await factory.CreateClientAsAsync(Role.Owner);
        var staffToken = staff.DefaultRequestHeaders.Authorization!.Parameter!;

        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync("/panel/auth/me", contractor)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(ContractorApi.Contractors, contractor)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync("/panel/users", contractor)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync("/app/auth/me", staffToken)).StatusCode);
    }

    [Fact]
    public async Task A_session_renews_only_at_its_own_door()
    {
        var (_, mobile) = await NewContractorAsync();
        var appToken = (await AppLoginAsync(mobile)).AppRefreshToken();
        var staffMobile = await factory.CreateUserAsync(Role.Operator);
        await _client.RequestCode(staffMobile);
        var staffToken = (await _client.Login(staffMobile, factory.Sms.LastCodeFor(staffMobile))).RefreshToken();

        var appAtPanel = await _client.RefreshAt("/panel/auth/refresh", RefreshCookie, appToken);
        var staffAtApp = await _client.RefreshAt("/app/auth/refresh", AppRefreshCookie, staffToken);
        var panelCookieAtApp = await _client.RefreshAt("/app/auth/refresh", RefreshCookie, staffToken);

        Assert.Equal("identity.refresh_invalid", await appAtPanel.ErrorCode());
        Assert.Equal("identity.refresh_invalid", await staffAtApp.ErrorCode());
        Assert.Equal("identity.refresh_invalid", await panelCookieAtApp.ErrorCode());
    }

    [Fact]
    public async Task Renewal_rotates_the_token_and_a_replayed_one_ends_the_session()
    {
        var (_, mobile) = await NewContractorAsync();
        var stolen = (await AppLoginAsync(mobile)).AppRefreshToken();
        var renewed = await _client.AppRefreshWith(stolen);
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        var current = renewed.AppRefreshToken();
        Assert.NotEqual(stolen, current);

        factory.Time.Advance(TimeSpan.FromSeconds(31));

        Assert.Equal("identity.refresh_invalid", await (await _client.AppRefreshWith(stolen)).ErrorCode());
        Assert.Equal("identity.refresh_invalid", await (await _client.AppRefreshWith(current)).ErrorCode());
    }

    [Fact]
    public async Task An_app_session_lasts_thirty_days_from_its_last_renewal()
    {
        var (_, mobile) = await NewContractorAsync();
        var token = (await AppLoginAsync(mobile)).AppRefreshToken();

        // Opened every four weeks, he never needs a new code.
        for (var month = 0; month < 3; month++)
        {
            factory.Time.Advance(TimeSpan.FromDays(29));
            var renewed = await _client.AppRefreshWith(token);
            Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
            token = renewed.AppRefreshToken();
        }

        factory.Time.Advance(TimeSpan.FromDays(30));
        var expired = await _client.AppRefreshWith(token);

        Assert.Equal("identity.refresh_invalid", await expired.ErrorCode());
        Assert.Contains("expires=thu, 01 jan 1970", expired.AppRefreshSetCookie()!.ToLowerInvariant(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logout_ends_the_app_session_and_clears_its_cookie()
    {
        var (_, mobile) = await NewContractorAsync();
        var token = (await AppLoginAsync(mobile)).AppRefreshToken();

        var request = new HttpRequestMessage(HttpMethod.Post, "/app/auth/logout");
        request.Headers.Add("Cookie", $"{AppRefreshCookie}={token}");
        var logout = await _client.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains("path=/app/auth", logout.AppRefreshSetCookie()!.ToLowerInvariant(), StringComparison.Ordinal);
        Assert.Equal("identity.refresh_invalid", await (await _client.AppRefreshWith(token)).ErrorCode());
    }

    /// <summary>Adds a contractor through the panel, as the office does; returns his id and mobile.</summary>
    private async Task<(Guid Id, string Mobile)> NewContractorAsync(string? fullName = null, string? mobile = null, HttpClient? office = null)
    {
        mobile ??= ApiFactory.NextMobile();
        if (office is not null)
        {
            return ((await office.CreateContractorAsync(fullName, mobile)).Id(), mobile);
        }

        using var client = await factory.CreateClientAsAsync(Role.Operator);
        return ((await client.CreateContractorAsync(fullName, mobile)).Id(), mobile);
    }

    private Task<HttpResponseMessage> AppLoginAsync(string mobile) => factory.AppLoginAsync(_client, mobile);

    private static string AccessToken(JsonElement session) => session.GetProperty("accessToken").GetString()!;

    private Task<HttpResponseMessage> GetAsync(string path, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return _client.SendAsync(request, Cancel);
    }
}
