using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using NetVips;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>Pictures made for the tests, and the photo routes called the way the panel does (ADR 0067).</summary>
internal static class PhotoApi
{
    /// <summary>
    /// A JPEG of noise, so it compresses as a real photo does; on its side and with the place it was
    /// taken, as a phone stores one, when asked.
    /// </summary>
    public static byte[] Jpeg(int width, int height, bool fromAPhone = false)
    {
        using var noise = Image.Gaussnoise(width, height, sigma: 40, mean: 128);
        using var grey = noise.Cast(Enums.BandFormat.Uchar);
        using var picture = grey.Bandjoin(grey, grey).Copy(interpretation: Enums.Interpretation.Srgb);
        if (!fromAPhone)
        {
            return picture.JpegsaveBuffer();
        }

        using var phone = picture.Mutate(mutable =>
        {
            mutable.Set(GValue.GIntType, "orientation", 6);
            mutable.Set(GValue.GStrType, "exif-ifd3-GPSLatitude", "34/1 47/1 0/1");
        });
        return phone.JpegsaveBuffer();
    }

    /// <summary>A PNG with nothing drawn on it, only transparent ground.</summary>
    public static byte[] TransparentPng(int width, int height)
    {
        using var clear = Image.Black(width, height, bands: 4).Copy(interpretation: Enums.Interpretation.Srgb);
        return clear.PngsaveBuffer();
    }

    public static async Task<HttpResponseMessage> SendPhotoAsync(this HttpClient client, Guid model, Guid fabric, Guid colour, byte[] file)
    {
        using var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return await client.PostAsync($"/panel/catalog/products/{model}/photos?fabricId={fabric}&colourId={colour}", content, Cancel);
    }

    /// <summary>Adds a photo and returns its id, the last of its fabric and colour; fails the test if it is refused.</summary>
    public static async Task<Guid> AddPhotoAsync(this HttpClient client, Guid model, Guid fabric, Guid colour)
    {
        var response = await client.SendPhotoAsync(model, fabric, colour, Jpeg(400, 500));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return PhotoIds(await response.Body(), fabric, colour)[^1];
    }

    /// <summary>The photos of one fabric and colour, in the order answered.</summary>
    public static List<Guid> PhotoIds(JsonElement photos, Guid fabric, Guid colour) =>
        photos.EnumerateArray()
            .Where(photo => photo.GetProperty("fabricId").GetGuid() == fabric && photo.GetProperty("colourId").GetGuid() == colour)
            .Select(photo => photo.GetProperty("id").GetGuid())
            .ToList();
}
