using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Yalfan.Application.Common.Sms;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Store;

/// <summary>A customer of the store logged in the way the store's server does it (ADR 0099).</summary>
internal static class CustomerApi
{
    /// <summary>A number new to the store, logged in; the client carries its session.</summary>
    public static async Task<(HttpClient Client, string Mobile)> NewCustomerAsync(this ApiFactory factory)
    {
        var mobile = ApiFactory.NextMobile();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

        await client.PostAsJsonAsync("/customer/auth/otp", new { mobileNumber = mobile }, Cancel);
        var code = factory.Sms.LastCodeFor(mobile, SmsKinds.StoreLoginCode);
        var login = await client.PostAsJsonAsync("/customer/auth/login", new { mobileNumber = mobile, code }, Cancel);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var secret = (await login.Body()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"Customer {secret}");
        return (client, mobile);
    }
}
