using System.Net;
using System.Text;
using System.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Notifications;
using Yalfan.Infrastructure;
using Yalfan.Infrastructure.Sms;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>
/// The Kavenegar adapter against a stand-in for Kavenegar's API, registered as the API registers
/// it, so the client's settings and its removed logging are tested too (ADR 0044). The answers
/// follow Kavenegar's documented shape; a real send is task 3.0b.
/// </summary>
public sealed class KavenegarSmsSenderTests
{
    private const string ApiKey = "4A6F2B7C9D-KEY-SECRET";
    private const string Code = "482913";
    private const string Mobile = "09121234567";

    private const string Approved = """
        {"return":{"status":200,"message":"تایید شد"},"entries":[{"messageid":8792343,"message":"…","status":1,
        "statustext":"در صف ارسال","sender":"2000660110","receptor":"09121234567","date":1356619709,"cost":1200}]}
        """;

    private static readonly SmsMessage LoginCode = new(
        Yalfan.Domain.Common.MobileNumber.Create(Mobile).Value,
        SmsKinds.LoginCode,
        new Dictionary<string, string> { ["code"] = Code });

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_code_is_posted_to_send_with_the_key_the_number_the_line_and_the_whole_text()
    {
        var kavenegar = new StubKavenegar((_, _) => Answer(HttpStatusCode.OK, Approved));
        await using var services = Services(kavenegar, new CapturingLoggerProvider());

        var receipt = await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.True(receipt.IsAccepted);
        Assert.Equal(SmsProviders.Kavenegar, receipt.Provider);
        Assert.Equal("8792343", receipt.ProviderMessageId);

        var (request, body) = Assert.Single(kavenegar.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri($"https://api.kavenegar.com/v1/{ApiKey}/sms/send.json"), request.RequestUri);
        var form = HttpUtility.ParseQueryString(body);
        Assert.Equal(Mobile, form["receptor"]);
        Assert.Equal("2000660110", form["sender"]);
        // Sms:Links is off by default: Kavenegar refuses a link until the account is allowed one
        // (status 420, ADR 0044 point 17), so the code is the last line alone.
        Assert.Equal($"کد ورود یلفان\nاین کد را به کسی ندهید.\n{Code}\nلغو11", form["message"]);

        // A login code is never tried again, so it carries no local id (ADR 0054).
        Assert.Null(form["localid"]);
    }

    [Fact]
    public async Task A_queued_message_carries_its_local_id_so_kavenegar_never_sends_it_twice()
    {
        var kavenegar = new StubKavenegar((_, _) => Answer(HttpStatusCode.OK, Approved));
        await using var services = Services(kavenegar, new CapturingLoggerProvider());
        var payment = new SmsMessage(LoginCode.To, SmsKinds.Payment, new Dictionary<string, string> { ["amount"] = "18000000" }, 8_123_456_789_012_345);

        await services.GetRequiredService<ISmsSender>().SendAsync(payment, Cancel);

        var form = HttpUtility.ParseQueryString(Assert.Single(kavenegar.Requests).Body);
        Assert.Equal("8123456789012345", form["localid"]);
        Assert.Equal("یلفان: ۱۸٬۰۰۰٬۰۰۰ ریال به شبای شما واریز شد.\nلغو11", form["message"]);
    }

    [Theory]
    [InlineData(411, false)]
    [InlineData(413, false)]
    [InlineData(422, false)]
    [InlineData(418, true)]
    [InlineData(403, true)]
    [InlineData(409, true)]
    [InlineData(412, true)]
    public async Task Only_a_refusal_of_the_message_itself_is_not_tried_again(int status, bool retryable)
    {
        // A wrong number or text stays wrong; the key, the line or the credit can be put right
        // within the day the queue keeps trying (ADR 0054).
        var kavenegar = new StubKavenegar((_, _) => Answer(
            (HttpStatusCode)status, $$"""{"return":{"status":{{status}},"message":"خطا"},"entries":null}"""));
        await using var services = Services(kavenegar, new CapturingLoggerProvider());

        var receipt = await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.Equal(retryable, receipt.Retryable);
    }

    [Theory]
    [InlineData(SmsKinds.LoginCode, "panel.yalfan.ir")]
    [InlineData(SmsKinds.AppLoginCode, "app.yalfan.ir")]
    [InlineData(SmsKinds.StoreLoginCode, "yalfan.ir")]
    public async Task With_links_on_each_doors_code_names_its_own_host(string kind, string host)
    {
        // The phone offers the code only on the site the message names (ADR 0044, ADR 0046), once
        // Kavenegar allows the account links (ADR 0044 point 17).
        var kavenegar = new StubKavenegar((_, _) => Answer(HttpStatusCode.OK, Approved));
        await using var services = Services(kavenegar, new CapturingLoggerProvider(), new() { ["Sms:Links"] = "true" });

        await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode with { Kind = kind }, Cancel);

        var (_, body) = Assert.Single(kavenegar.Requests);
        Assert.Equal($"کد ورود یلفان\nاین کد را به کسی ندهید.\n@{host} #{Code}\nلغو11", HttpUtility.ParseQueryString(body)["message"]);
    }

    [Fact]
    public async Task Without_a_line_the_accounts_default_line_sends()
    {
        var kavenegar = new StubKavenegar((_, _) => Answer(HttpStatusCode.OK, Approved));
        await using var services = Services(kavenegar, new CapturingLoggerProvider(), new() { ["Sms:Kavenegar:Sender"] = string.Empty });

        await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.Null(HttpUtility.ParseQueryString(Assert.Single(kavenegar.Requests).Body)["sender"]);
    }

    [Theory]
    [InlineData(403, "the API key is wrong")]
    [InlineData(418, "the account's credit has run out")]
    [InlineData(501, "a trial account sends only to its owner's own number")]
    [InlineData(409, "Kavenegar cannot answer now")]
    public async Task A_refusal_comes_back_with_kavenegars_status_and_is_logged_with_its_meaning(int status, string meaning)
    {
        var kavenegar = new StubKavenegar((_, _) => Answer(
            (HttpStatusCode)status, $$"""{"return":{"status":{{status}},"message":"خطا"},"entries":null}"""));
        var logs = new CapturingLoggerProvider();
        await using var services = Services(kavenegar, logs);

        var receipt = await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.False(receipt.IsAccepted);
        Assert.Equal(status.ToString(System.Globalization.CultureInfo.InvariantCulture), receipt.Failure);
        Assert.Null(receipt.ProviderMessageId);
        Assert.Contains(logs.Lines, line => line.Contains($"status {status}, {meaning}", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_answer_that_is_not_kavenegars_comes_back_as_its_http_status()
    {
        var kavenegar = new StubKavenegar((_, _) => Answer(HttpStatusCode.BadGateway, "<html>Bad Gateway</html>"));
        await using var services = Services(kavenegar, new CapturingLoggerProvider());

        var receipt = await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.Equal("http_502", receipt.Failure);
    }

    [Fact]
    public async Task An_answer_in_a_character_set_that_cannot_be_read_comes_back_as_its_http_status()
    {
        var kavenegar = new StubKavenegar((_, _) =>
        {
            var answer = Answer(HttpStatusCode.OK, Approved);
            answer.Content.Headers.ContentType!.CharSet = "no-such-charset";
            return answer;
        });
        await using var services = Services(kavenegar, new CapturingLoggerProvider());

        var receipt = await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.Equal("http_200", receipt.Failure);
    }

    [Fact]
    public async Task An_unreachable_kavenegar_comes_back_as_network()
    {
        var kavenegar = new StubKavenegar((_, _) =>
            throw new HttpRequestException(HttpRequestError.NameResolutionError, "No such host is known."));
        await using var services = Services(kavenegar, new CapturingLoggerProvider());

        var receipt = await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.Equal("network", receipt.Failure);
        Assert.True(receipt.Retryable);
    }

    [Fact]
    public async Task A_kavenegar_that_does_not_answer_in_time_comes_back_as_timeout()
    {
        var kavenegar = new StubKavenegar((_, _) => throw new InvalidOperationException("not used"))
        {
            Hang = true,
        };
        await using var services = Services(kavenegar, new CapturingLoggerProvider(), timeout: TimeSpan.FromMilliseconds(200));

        var receipt = await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.Equal("timeout", receipt.Failure);
        Assert.True(receipt.Retryable);
    }

    [Fact]
    public async Task The_key_and_the_code_never_reach_a_log()
    {
        var logs = new CapturingLoggerProvider();
        var answers = new Queue<Func<HttpResponseMessage>>(
        [
            () => Answer(HttpStatusCode.OK, Approved),
            () => Answer((HttpStatusCode)418, """{"return":{"status":418,"message":"اعتبار کافی نیست"},"entries":null}"""),
            () => Answer(HttpStatusCode.BadGateway, $"<html>{Code}</html>"),
        ]);
        var kavenegar = new StubKavenegar((_, _) => answers.Dequeue()());
        await using var services = Services(kavenegar, logs);
        var sms = services.GetRequiredService<ISmsSender>();

        for (var i = 0; i < 3; i++)
        {
            await sms.SendAsync(LoginCode, Cancel);
        }

        // The refusal was logged, so the capture works; neither secret is in any line of any category.
        Assert.Contains(logs.Lines, line => line.Contains("status 418", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains(ApiKey, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains(Code, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Where_the_messages_are_is_asked_by_post_with_their_ids_and_each_status_is_read()
    {
        var kavenegar = new StubKavenegar((_, _) => Answer(HttpStatusCode.OK, """
            {"return":{"status":200,"message":"تایید شد"},"entries":[
            {"messageid":85463238,"status":10,"statustext":"رسیده به گیرنده"},
            {"messageid":85463239,"status":4,"statustext":"ارسال به مخابرات"},
            {"messageid":85463240,"status":11,"statustext":"نرسیده به گیرنده"},
            {"messageid":85463241,"status":100,"statustext":"شناسه نامعتبر"}]}
            """));
        await using var services = Services(kavenegar, new CapturingLoggerProvider());

        var reports = await services.GetRequiredService<ISmsSender>()
            .CheckAsync(["85463238", "85463239", "85463240", "85463241"], Cancel);

        var (request, body) = Assert.Single(kavenegar.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri($"https://api.kavenegar.com/v1/{ApiKey}/sms/status.json"), request.RequestUri);
        Assert.Equal("85463238,85463239,85463240,85463241", HttpUtility.ParseQueryString(body)["messageid"]);
        Assert.Equal(
            [
                new SmsDeliveryReport("85463238", SmsDelivery.Delivered, "10"),
                new SmsDeliveryReport("85463239", SmsDelivery.Pending, "4"),
                new SmsDeliveryReport("85463240", SmsDelivery.NotDelivered, "11"),
                new SmsDeliveryReport("85463241", SmsDelivery.Unknown, "100"),
            ],
            reports);
    }

    [Theory]
    [InlineData(1, SmsDelivery.Pending)]
    [InlineData(2, SmsDelivery.Pending)]
    [InlineData(5, SmsDelivery.Pending)]
    [InlineData(6, SmsDelivery.NotDelivered)]
    [InlineData(10, SmsDelivery.Delivered)]
    [InlineData(13, SmsDelivery.NotDelivered)]
    [InlineData(14, SmsDelivery.NotDelivered)]
    [InlineData(100, SmsDelivery.Unknown)]
    [InlineData(7, SmsDelivery.Pending)]
    public void Each_of_kavenegars_statuses_means_a_delivery(int status, SmsDelivery delivery)
    {
        // A status its documentation does not list is still on its way, and is asked about again.
        Assert.Equal(delivery, KavenegarSmsSender.DeliveryOf(status));
    }

    [Fact]
    public async Task A_status_kavenegar_refuses_to_give_is_logged_and_asked_again_later_with_the_key_in_no_log()
    {
        var logs = new CapturingLoggerProvider();
        var kavenegar = new StubKavenegar((_, _) => Answer(
            HttpStatusCode.Forbidden, """{"return":{"status":403,"message":"کلید نامعتبر"},"entries":null}"""));
        await using var services = Services(kavenegar, logs);

        var reports = await services.GetRequiredService<ISmsSender>().CheckAsync(["85463238"], Cancel);

        Assert.Empty(reports);
        Assert.Contains(logs.Lines, line => line.Contains("status 403, the API key is wrong", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains(ApiKey, StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_unreachable_kavenegar_gives_no_status_and_nothing_is_asked_for_no_ids()
    {
        var kavenegar = new StubKavenegar((_, _) =>
            throw new HttpRequestException(HttpRequestError.NameResolutionError, "No such host is known."));
        await using var services = Services(kavenegar, new CapturingLoggerProvider());
        var sender = services.GetRequiredService<ISmsSender>();

        Assert.Empty(await sender.CheckAsync(["85463238"], Cancel));
        Assert.Single(kavenegar.Requests);

        Assert.Empty(await sender.CheckAsync([], Cancel));
        Assert.Single(kavenegar.Requests);
    }

    [Fact]
    public async Task With_kavenegar_the_development_outbox_is_empty()
    {
        await using var services = Services(new StubKavenegar((_, _) => Answer(HttpStatusCode.OK, Approved)), new CapturingLoggerProvider());

        await services.GetRequiredService<ISmsSender>().SendAsync(LoginCode, Cancel);

        Assert.Null(services.GetRequiredService<ISmsOutbox>().Last(LoginCode.To, SmsKinds.LoginCode));
    }

    private static ServiceProvider Services(
        StubKavenegar kavenegar,
        CapturingLoggerProvider logs,
        Dictionary<string, string?>? overrides = null,
        TimeSpan? timeout = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Sms:Provider"] = SmsProviders.Kavenegar,
            ["Sms:PanelHost"] = "panel.yalfan.ir",
            ["Sms:AppHost"] = "app.yalfan.ir",
            ["Sms:StoreHost"] = "yalfan.ir",
            ["Sms:Kavenegar:ApiKey"] = ApiKey,
            ["Sms:Kavenegar:Sender"] = "2000660110",
        };
        foreach (var (key, value) in overrides ?? [])
        {
            settings[key] = value;
        }

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = "Production" });
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        services.AddHttpClient<KavenegarSmsSender>(client =>
            {
                if (timeout is not null)
                {
                    client.Timeout = timeout.Value;
                }
            })
            .ConfigurePrimaryHttpMessageHandler(() => kavenegar);
        return services.BuildServiceProvider();
    }

    private static HttpResponseMessage Answer(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>Kavenegar's API as far as the adapter sees it: keeps each request and answers as told.</summary>
    private sealed class StubKavenegar(Func<HttpRequestMessage, string, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

        /// <summary>Never answers, as a stuck provider would.</summary>
        public bool Hang { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request, body));
            if (Hang)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return answer(request, body);
        }
    }
}
