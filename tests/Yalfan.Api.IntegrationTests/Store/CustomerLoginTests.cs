using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Auth;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Store;

/// <summary>
/// A customer logs in at the store (task 12.1, ADR 0099): any number gets a code, within limits per number and over all; the
/// first right code makes the customer; his session is a secret of its own that opens the customer's door alone, and is over at
/// once when it is ended.
/// </summary>
public sealed class CustomerLoginTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task A_number_nobody_knows_gets_a_code_and_the_code_makes_its_customer()
    {
        var mobile = ApiFactory.NextMobile();

        var asked = await AskAsync(mobile);

        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        Assert.Equal(120, (await asked.Body()).GetProperty("resendAfterSeconds").GetInt32());
        // The store's own kind of code, worded with the store's host; no other door sends one.
        Assert.Equal(1, factory.Sms.CountFor(mobile, SmsKinds.StoreLoginCode));
        Assert.Equal(1, factory.Sms.AllCountFor(mobile));
        // Only typed so far: nobody has proved it is his.
        Assert.Equal(0, await CustomersAsync(mobile));

        var login = await LogInAsync(mobile, CodeOf(mobile));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        // Never kept on the way: the secret of a login is in it.
        Assert.Equal("no-store", login.Headers.CacheControl!.ToString());
        Assert.False(login.Headers.Contains("Set-Cookie"));
        var session = await login.Body();
        Assert.Equal(factory.Time.GetUtcNow() + TimeSpan.FromDays(30), session.GetProperty("expiresAt").GetDateTimeOffset());
        Assert.Equal(1, await CustomersAsync(mobile));

        var me = await MeAsync(session.GetProperty("token").GetString()!);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(mobile, (await me.Body()).GetProperty("mobileNumber").GetString());
    }

    [Fact]
    public async Task The_same_number_is_the_same_customer_however_it_is_typed()
    {
        var mobile = ApiFactory.NextMobile();
        await SessionAsync(mobile);

        factory.Time.Advance(TimeSpan.FromMinutes(2));
        var persian = string.Concat("+98" + mobile[1..]).Replace('1', '۱').Replace('2', '۲');
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(persian)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LogInAsync(persian, CodeOf(mobile))).StatusCode);

        Assert.Equal(1, await CustomersAsync(mobile));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0912")]
    [InlineData("08134422401")]
    public async Task What_is_no_mobile_gets_no_code(string typed)
    {
        var asked = await AskAsync(typed);

        Assert.Equal(HttpStatusCode.BadRequest, asked.StatusCode);
        Assert.Equal("mobileNumber", (await asked.Body()).GetProperty("errors")[0].GetProperty("field").GetString());
    }

    [Fact]
    public async Task Asked_again_too_soon_it_sends_nothing_and_says_how_long_is_left()
    {
        var mobile = ApiFactory.NextMobile();
        await AskAsync(mobile);

        factory.Time.Advance(TimeSpan.FromSeconds(50));
        var again = await AskAsync(mobile);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(70, (await again.Body()).GetProperty("resendAfterSeconds").GetInt32());
        Assert.Equal(1, factory.Sms.CountFor(mobile, SmsKinds.StoreLoginCode));

        // The code sent the first time is the one that works.
        Assert.Equal(HttpStatusCode.OK, (await LogInAsync(mobile, CodeOf(mobile))).StatusCode);

        // It has been used, so whoever holds the number may have another at once.
        Assert.Equal(120, (await (await AskAsync(mobile)).Body()).GetProperty("resendAfterSeconds").GetInt32());
        Assert.Equal(2, factory.Sms.CountFor(mobile, SmsKinds.StoreLoginCode));
    }

    [Fact]
    public async Task One_number_gets_five_codes_in_an_hour_and_ten_in_a_day_and_then_is_told_so()
    {
        var mobile = ApiFactory.NextMobile();
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await AskAsync(mobile)).StatusCode);
            factory.Time.Advance(TimeSpan.FromMinutes(2));
        }

        await RefusedAsync(mobile);

        factory.Time.Advance(TimeSpan.FromHours(1));
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await AskAsync(mobile)).StatusCode);
            factory.Time.Advance(TimeSpan.FromMinutes(2));
        }

        factory.Time.Advance(TimeSpan.FromHours(2));
        await RefusedAsync(mobile);
        Assert.Equal(10, factory.Sms.CountFor(mobile, SmsKinds.StoreLoginCode));

        factory.Time.Advance(TimeSpan.FromHours(23));
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(mobile)).StatusCode);
    }

    [Fact]
    public async Task Five_wrong_tries_kill_the_code_and_a_used_or_late_one_is_dead()
    {
        var mobile = ApiFactory.NextMobile();
        await AskAsync(mobile);
        var code = CodeOf(mobile);
        for (var i = 0; i < 5; i++)
        {
            await FailsAsync(mobile, code == "000000" ? "111111" : "000000", "identity.otp_invalid");
        }

        await FailsAsync(mobile, code, "identity.otp_expired");

        factory.Time.Advance(TimeSpan.FromMinutes(2));
        await AskAsync(mobile);
        var used = CodeOf(mobile);
        Assert.Equal(HttpStatusCode.OK, (await LogInAsync(mobile, used)).StatusCode);
        await FailsAsync(mobile, used, "identity.otp_expired");

        await AskAsync(mobile);
        factory.Time.Advance(OtpCode.Lifetime);
        await FailsAsync(mobile, CodeOf(mobile), "identity.otp_expired");

        // A number that was sent none.
        await FailsAsync(ApiFactory.NextMobile(), "123456", "identity.otp_expired");
    }

    [Fact]
    public async Task Wrong_tries_sent_at_the_same_moment_each_count_and_the_sixth_finds_the_code_dead()
    {
        var mobile = ApiFactory.NextMobile();
        await AskAsync(mobile);
        var code = CodeOf(mobile);

        var answers = await Task.WhenAll(Wrong(code, 12).Select(wrong => LogInAsync(mobile, wrong)));

        var errors = await Task.WhenAll(answers.Select(answer => answer.ErrorCode()));
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode));
        Assert.Equal(5, errors.Count(error => error == "identity.otp_invalid"));
        Assert.Equal(7, errors.Count(error => error == "identity.otp_expired"));
        await FailsAsync(mobile, code, "identity.otp_expired");
    }

    [Fact]
    public async Task The_right_code_among_wrong_ones_logs_in_or_is_dead_like_them_and_is_never_told_apart()
    {
        for (var round = 0; round < 5; round++)
        {
            var mobile = ApiFactory.NextMobile();
            await AskAsync(mobile);
            var code = CodeOf(mobile);

            var right = LogInAsync(mobile, code);
            var answers = await Task.WhenAll([right, .. Wrong(code, 8).Select(wrong => LogInAsync(mobile, wrong))]);

            Assert.All(answers[1..], answer => Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode));
            var loggedIn = answers[0].StatusCode == HttpStatusCode.OK;
            if (!loggedIn)
            {
                Assert.Equal("identity.otp_expired", await answers[0].ErrorCode());
            }

            Assert.Equal(loggedIn ? 1 : 0, await CustomersAsync(mobile));
        }
    }

    [Fact]
    public async Task A_number_asked_for_many_times_at_the_same_moment_is_sent_one_code()
    {
        var mobile = ApiFactory.NextMobile();

        var answers = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => AskAsync(mobile)));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
        Assert.Equal(1, factory.Sms.CountFor(mobile, SmsKinds.StoreLoginCode));
    }

    [Fact]
    public async Task A_code_the_store_waits_to_send_holds_back_none_of_the_workshops()
    {
        // The SMS service slow to answer for a buyer, as it would be with a hundred of them in line (ADR 0099 point 14).
        var buyer = ApiFactory.NextMobile();
        var staff = await factory.CreateUserAsync(Role.Operator);
        factory.Sms.HoldFor(buyer);
        try
        {
            await AskAsync(buyer);
            await _client.RequestCode(staff);

            using var wait = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
            wait.CancelAfter(TimeSpan.FromSeconds(10));
            while (factory.Sms.SentTo(staff).Count == 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20), wait.Token);
            }

            Assert.Empty(factory.Sms.SentTo(buyer));
        }
        finally
        {
            factory.Sms.Release(buyer);
        }

        Assert.Equal(1, factory.Sms.CountFor(buyer, SmsKinds.StoreLoginCode));
    }

    [Fact]
    public async Task One_code_sent_twice_at_the_same_moment_logs_in_once()
    {
        // A button pressed twice, by a number new to the store: two requests, each with the right code.
        var mobile = ApiFactory.NextMobile();
        await AskAsync(mobile);
        var code = CodeOf(mobile);

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => LogInAsync(mobile, code)));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.All(
            answers.Where(answer => answer.StatusCode != HttpStatusCode.OK),
            answer => Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode));
        Assert.Equal(1, await CustomersAsync(mobile));
    }

    [Fact]
    public async Task One_number_of_a_manager_a_contractor_and_a_customer_opens_each_door_apart()
    {
        var mobile = await factory.CreateUserAsync(Role.Manager);
        using (var office = await factory.CreateClientAsAsync(Role.Operator))
        {
            await office.CreateContractorAsync(null, mobile);
        }

        await _client.RequestCode(mobile);
        await _client.RequestAppCode(mobile);
        await AskAsync(mobile);
        var panelCode = factory.Sms.LastCodeFor(mobile);
        var appCode = factory.Sms.LastCodeFor(mobile, SmsKinds.AppLoginCode);
        var storeCode = CodeOf(mobile);

        // No door takes another's code.
        if (panelCode != storeCode && appCode != storeCode)
        {
            await FailsAsync(mobile, panelCode, "identity.otp_invalid");
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.Login(mobile, storeCode)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.AppLogin(mobile, storeCode)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await LogInAsync(mobile, storeCode)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.Login(mobile, panelCode)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.AppLogin(mobile, appCode)).StatusCode);
    }

    [Fact]
    public async Task A_customers_session_opens_nothing_of_the_panels_or_the_apps_and_theirs_nothing_of_his()
    {
        var customer = await SessionAsync(ApiFactory.NextMobile());
        foreach (var path in new[] { "/panel/auth/me", "/panel/users", "/app/auth/me", "/app/account" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(path, "Customer", customer)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(path, "Bearer", customer)).StatusCode);
        }

        // Nor does it renew a session of theirs.
        Assert.Equal("identity.refresh_invalid", await (await _client.RefreshWith(customer)).ErrorCode());
        Assert.Equal("identity.refresh_invalid", await (await _client.AppRefreshWith(customer)).ErrorCode());

        using var owner = await factory.CreateClientAsAsync(Role.Owner);
        var token = owner.DefaultRequestHeaders.Authorization!.Parameter!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/customer/me", "Bearer", token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/customer/me", "Customer", token)).StatusCode);
    }

    [Fact]
    public async Task A_session_is_over_at_once_when_it_is_ended_and_the_others_stay()
    {
        var mobile = ApiFactory.NextMobile();
        var phone = await SessionAsync(mobile);
        var computer = await SessionAsync(mobile);

        Assert.Equal(HttpStatusCode.NoContent, (await LogOutAsync(phone)).StatusCode);

        var over = await MeAsync(phone);
        Assert.Equal(HttpStatusCode.Unauthorized, over.StatusCode);
        Assert.Equal("no-store", over.Headers.CacheControl!.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await LogOutAsync(phone)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await MeAsync(computer)).StatusCode);
    }

    [Fact]
    public async Task A_session_lasts_thirty_days_from_its_login_whether_it_is_used_or_not()
    {
        var session = await SessionAsync(ApiFactory.NextMobile());

        factory.Time.Advance(TimeSpan.FromDays(29));
        Assert.Equal(HttpStatusCode.OK, (await MeAsync(session)).StatusCode);

        factory.Time.Advance(TimeSpan.FromDays(1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(session)).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task A_made_up_secret_opens_nothing(string secret)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(secret)).StatusCode);
    }

    [Fact]
    public async Task The_database_holds_no_code_and_no_secret_and_the_audit_no_number()
    {
        var mobile = ApiFactory.NextMobile();
        var secret = await SessionAsync(mobile);
        var number = MobileNumber.Create(mobile).Value;

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var customer = await db.Customers.AsNoTracking().SingleAsync(each => each.MobileNumber == number, Cancel);
        var session = await db.CustomerSessions.AsNoTracking().SingleAsync(each => each.CustomerId == customer.Id, Cancel);
        var otp = await db.OtpCodes.AsNoTracking().SingleAsync(each => each.MobileNumber == number, Cancel);
        var entries = await db.AuditEntries.AsNoTracking().Where(entry => entry.EntityId == customer.Id.ToString()).ToListAsync(Cancel);

        Assert.DoesNotContain(secret, session.TokenHash, StringComparison.Ordinal);
        Assert.Equal(64, session.TokenHash.Length);
        Assert.Null(otp.UserId);
        Assert.DoesNotContain(CodeOf(mobile), otp.CodeHash[..6], StringComparison.Ordinal);

        // That a customer was made is recorded, by nobody of the workshop, and without his number, which must be possible to
        // take off (ADR 0097 point 5).
        var made = Assert.Single(entries);
        Assert.Null(made.UserId);
        Assert.DoesNotContain(mobile, made.Changes, StringComparison.Ordinal);
        Assert.False(await db.AuditEntries.AnyAsync(entry => entry.EntityType == "customer_sessions" || entry.EntityType == "otp_codes", Cancel));
    }

    private Task<HttpResponseMessage> AskAsync(string mobile) =>
        _client.PostAsJsonAsync("/customer/auth/otp", new { mobileNumber = mobile }, Cancel);

    private Task<HttpResponseMessage> LogInAsync(string mobile, string code) =>
        _client.PostAsJsonAsync("/customer/auth/login", new { mobileNumber = mobile, code }, Cancel);

    private string CodeOf(string mobile) => factory.Sms.LastCodeFor(mobile, SmsKinds.StoreLoginCode);

    private async Task FailsAsync(string mobile, string code, string error)
    {
        var answer = await LogInAsync(mobile, code);
        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
        Assert.Equal(error, await answer.ErrorCode());
    }

    private async Task RefusedAsync(string mobile)
    {
        var sent = factory.Sms.CountFor(mobile, SmsKinds.StoreLoginCode);
        var refused = await AskAsync(mobile);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("identity.codes_exhausted", await refused.ErrorCode());
        Assert.Equal(sent, factory.Sms.CountFor(mobile, SmsKinds.StoreLoginCode));
    }

    /// <summary>So many codes, none of them this one.</summary>
    private static IEnumerable<string> Wrong(string code, int count) =>
        Enumerable.Range(100_000, count + 1).Select(number => number.ToString(CultureInfo.InvariantCulture)).Where(typed => typed != code).Take(count);

    /// <summary>Logs in with a code of its own; the secret the store's server would keep in the browser.</summary>
    private async Task<string> SessionAsync(string mobile)
    {
        Assert.Equal(HttpStatusCode.OK, (await AskAsync(mobile)).StatusCode);
        var login = await LogInAsync(mobile, CodeOf(mobile));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (await login.Body()).GetProperty("token").GetString()!;
    }

    private Task<HttpResponseMessage> MeAsync(string session) => GetAsync("/customer/me", "Customer", session);

    private Task<HttpResponseMessage> LogOutAsync(string session) =>
        SendAsync(HttpMethod.Post, "/customer/auth/logout", "Customer", session);

    private Task<HttpResponseMessage> GetAsync(string path, string scheme, string secret) => SendAsync(HttpMethod.Get, path, scheme, secret);

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string scheme, string secret)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation("Authorization", $"{scheme} {secret}");
        return _client.SendAsync(request, Cancel);
    }

    private async Task<int> CustomersAsync(string mobile)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var number = MobileNumber.Create(mobile).Value;
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .Customers.CountAsync(customer => customer.MobileNumber == number, Cancel);
    }
}
