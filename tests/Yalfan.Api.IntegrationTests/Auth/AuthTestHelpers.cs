using System.Net.Http.Json;
using System.Text.Json;

namespace Yalfan.Api.IntegrationTests.Auth;

internal static class AuthTestHelpers
{
    public const string RefreshCookie = "yalfan_refresh";

    /// <summary>The app's own refresh cookie (ADR 0046).</summary>
    public const string AppRefreshCookie = "yalfan_app_refresh";

    public static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> RequestCode(this HttpClient client, string mobile) =>
        client.PostAsJsonAsync("/panel/auth/otp", new { mobileNumber = mobile }, Cancel);

    public static Task<HttpResponseMessage> Login(this HttpClient client, string mobile, string code) =>
        client.PostAsJsonAsync("/panel/auth/login", new { mobileNumber = mobile, code }, Cancel);

    /// <summary>Asks the app's door for a contractor's code (ADR 0046).</summary>
    public static Task<HttpResponseMessage> RequestAppCode(this HttpClient client, string mobile) =>
        client.PostAsJsonAsync("/app/auth/otp", new { mobileNumber = mobile }, Cancel);

    public static Task<HttpResponseMessage> AppLogin(this HttpClient client, string mobile, string code) =>
        client.PostAsJsonAsync("/app/auth/login", new { mobileNumber = mobile, code }, Cancel);

    /// <summary>Renews with an explicit refresh token, as a copied cookie would be sent.</summary>
    public static Task<HttpResponseMessage> RefreshWith(this HttpClient client, string? refreshToken) =>
        client.RefreshAt("/panel/auth/refresh", RefreshCookie, refreshToken);

    /// <summary>Renews at the app's door with an explicit refresh token in the app's cookie.</summary>
    public static Task<HttpResponseMessage> AppRefreshWith(this HttpClient client, string? refreshToken) =>
        client.RefreshAt("/app/auth/refresh", AppRefreshCookie, refreshToken);

    /// <summary>Renews at <paramref name="path"/>, sending the token in the cookie named <paramref name="cookie"/>.</summary>
    public static Task<HttpResponseMessage> RefreshAt(this HttpClient client, string path, string cookie, string? refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (refreshToken is not null)
        {
            request.Headers.Add("Cookie", $"{cookie}={refreshToken}");
        }

        return client.SendAsync(request, Cancel);
    }

    /// <summary>The raw Set-Cookie header for the refresh cookie, or null.</summary>
    public static string? RefreshSetCookie(this HttpResponseMessage response) => response.SetCookie(RefreshCookie);

    /// <summary>The raw Set-Cookie header for the app's refresh cookie, or null.</summary>
    public static string? AppRefreshSetCookie(this HttpResponseMessage response) => response.SetCookie(AppRefreshCookie);

    /// <summary>The refresh token value set by this response.</summary>
    public static string RefreshToken(this HttpResponseMessage response) => response.CookieValue(RefreshCookie);

    /// <summary>The app's refresh token value set by this response.</summary>
    public static string AppRefreshToken(this HttpResponseMessage response) => response.CookieValue(AppRefreshCookie);

    private static string? SetCookie(this HttpResponseMessage response, string cookie) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(value => value.StartsWith(cookie + "=", StringComparison.Ordinal))
            : null;

    private static string CookieValue(this HttpResponseMessage response, string cookie)
    {
        var header = response.SetCookie(cookie) ?? throw new InvalidOperationException($"No {cookie} cookie was set.");
        return header[(cookie.Length + 1)..header.IndexOf(';', StringComparison.Ordinal)];
    }

    public static async Task<string?> ErrorCode(this HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancel));
        return document.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    public static async Task<JsonElement> Body(this HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancel));
        return document.RootElement.Clone();
    }
}
