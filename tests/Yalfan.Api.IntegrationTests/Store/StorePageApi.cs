using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Yalfan.Api.IntegrationTests.Catalog;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Store;

/// <summary>The store's first page called the way the panel does (task 11.4h, ADR 0087).</summary>
internal static class StorePageApi
{
    public const string Page = "/panel/store-page";

    public static async Task<HttpResponseMessage> PutPagePhotoAsync(
        this HttpClient client, string place, byte[] file, Guid? category = null, Guid? replaces = null)
    {
        using var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var query = QueryString.Empty;
        query = category is { } group ? query.Add("categoryId", group.ToString()) : query;
        query = replaces is { } there ? query.Add("replaces", there.ToString()) : query;
        return await client.PutAsync($"{Page}/photos/{place}{query}", content, Cancel);
    }

    /// <summary>
    /// Puts a photo in a place, instead of the one the page shows there, and returns its id; fails the test if it
    /// is refused.
    /// </summary>
    public static async Task<Guid> NewPagePhotoAsync(this HttpClient client, string place, Guid? category = null)
    {
        var there = await client.PagePhotoAsync(place, category);
        var response = await client.PutPagePhotoAsync(place, PhotoApi.Jpeg(400, 500), category, there);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return PhotoAt(await response.Body(), place, category) ?? throw new InvalidOperationException($"No photo at {place}.");
    }

    /// <summary>The photo a place has now, or null; also null for a group the page does not list.</summary>
    private static async Task<Guid?> PagePhotoAsync(this HttpClient client, string place, Guid? category)
    {
        var page = await (await client.GetAsync(Page, Cancel)).Body();
        return category is { } id && !page.GetProperty("groups").EnumerateArray().Any(group => group.GetProperty("categoryId").GetGuid() == id)
            ? null
            : PhotoAt(page, place, category);
    }

    /// <summary>The photo in a place as the panel is answered, or null.</summary>
    public static Guid? PhotoAt(JsonElement page, string place, Guid? category = null)
    {
        var photo = category is { } id ? GroupOf(page, id).GetProperty("photo") : page.GetProperty(place);
        return photo.ValueKind == JsonValueKind.Null ? null : photo.GetProperty("id").GetGuid();
    }

    public static JsonElement GroupOf(JsonElement page, Guid category) =>
        page.GetProperty("groups").EnumerateArray().Single(group => group.GetProperty("categoryId").GetGuid() == category);
}
