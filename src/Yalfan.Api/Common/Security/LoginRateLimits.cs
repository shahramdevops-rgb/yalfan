using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Yalfan.Api.Common.Security;

/// <summary>How many login requests one client IP may make in a window (<c>LoginRateLimits</c>; ADR 0008).</summary>
public sealed class LoginRateLimitOptions
{
    public const string SectionName = "LoginRateLimits";

    /// <summary>Requests for a login code (<c>…/auth/otp</c>), each one an SMS.</summary>
    public int CodesPerWindow { get; set; } = 5;

    /// <summary>Tries of a code (<c>…/auth/login</c>), room for a few typing mistakes.</summary>
    public int LoginsPerWindow { get; set; } = 10;

    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(10);
}

/// <summary>
/// A limit per client IP on asking for a login code and on trying one (ADR 0008), on top of the
/// limits per number (ADR 0012): those stop one number being tried many times, this stops one
/// machine trying many numbers, each one a paid SMS. Five staff share the office's one IP, so
/// the numbers leave room for a normal morning. The app's door has the same limits, counted apart
/// (ADR 0046), so a flood at one door never keeps the other's people out. The session routes (<c>/refresh</c>,
/// <c>/logout</c>, <c>/me</c>) are not limited: every open tab renews itself on its own, and a
/// refresh token cannot be guessed. A refusal is a 429 with <c>request.too_many</c> and
/// <c>Retry-After</c>, and a warning with the IP in the log.
/// </summary>
public static partial class LoginRateLimits
{
    public const string LoginCode = "login-code";
    public const string Login = "login";
    public const string AppLoginCode = "app-login-code";
    public const string AppLogin = "app-login";

    public static IServiceCollection AddLoginRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LoginRateLimitOptions>()
            .Bind(configuration.GetSection(LoginRateLimitOptions.SectionName))
            .Validate(
                limits => limits.CodesPerWindow > 0 && limits.LoginsPerWindow > 0 && limits.Window > TimeSpan.Zero,
                "LoginRateLimits: every limit and the window must be greater than zero.")
            .ValidateOnStart();

        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<LoginRateLimitOptions>>((limiter, options) =>
            {
                var limits = options.Value;
                limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                limiter.OnRejected = OnRejectedAsync;
                limiter.AddPolicy(LoginCode, context => PerClient(context, limits.CodesPerWindow, limits.Window));
                limiter.AddPolicy(Login, context => PerClient(context, limits.LoginsPerWindow, limits.Window));
                limiter.AddPolicy(AppLoginCode, context => PerClient(context, limits.CodesPerWindow, limits.Window));
                limiter.AddPolicy(AppLogin, context => PerClient(context, limits.LoginsPerWindow, limits.Window));
            });

        return services;
    }

    /// <summary>
    /// The client's IP as the API sees it once the proxy has been believed (<see cref="ProxySetup"/>),
    /// for the log.
    /// </summary>
    public static string ClientIp(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    /// <summary>
    /// The key a client is counted under: its IPv4 address, or the /64 network of an IPv6 one,
    /// because one IPv6 connection usually holds a whole /64 and could change its address at will.
    /// </summary>
    internal static string ClientKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return $"{new IPAddress(bytes)}/64";
    }

    /// <summary>A sliding window in ten steps, so the limit does not reset all at once on the minute.</summary>
    private static RateLimitPartition<string> PerClient(HttpContext context, int permits, TimeSpan window) =>
        RateLimitPartition.GetSlidingWindowLimiter(
            ClientKey(context.Connection.RemoteIpAddress),
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = window,
                SegmentsPerWindow = 10,
                QueueLimit = 0,
            });

    /// <summary>
    /// <c>Retry-After</c> is the whole window: a sliding window cannot say when its next permit
    /// frees, and by then every one is back. The body is left to the error pipeline, which turns
    /// the bare 429 into a ProblemDetails with its code (<see cref="Errors.RequestErrorCodes"/>),
    /// as for an unknown route.
    /// </summary>
    private static ValueTask OnRejectedAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        var window = httpContext.RequestServices.GetRequiredService<IOptions<LoginRateLimitOptions>>().Value.Window;
        httpContext.Response.Headers.RetryAfter =
            ((int)Math.Ceiling(window.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

        var logger = httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(LoginRateLimits));
        LogRefused(logger, httpContext.Request.Path, ClientIp(httpContext));
        return ValueTask.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Too many login requests to {Path} from {ClientIp}; refused")]
    private static partial void LogRefused(ILogger logger, string path, string clientIp);
}
