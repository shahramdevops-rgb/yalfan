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

    /// <summary>Sends a photo: of a new bag of the model, made by it, when no <paramref name="bag"/> is given.</summary>
    public static async Task<HttpResponseMessage> SendPhotoAsync(this HttpClient client, Guid model, Guid? bag, byte[] file)
    {
        using var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var address = bag is { } id
            ? $"/panel/catalog/products/{model}/patterns/{id}/photos"
            : $"/panel/catalog/products/{model}/patterns";
        return await client.PostAsync(address, content, Cancel);
    }

    /// <summary>Makes a new bag of the model by its first photo; fails the test if it is refused.</summary>
    public static async Task<(Guid Bag, Guid Photo)> NewBagAsync(this HttpClient client, Guid model)
    {
        var response = await client.SendPhotoAsync(model, bag: null, Jpeg(400, 500));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bag = (await response.Body()).EnumerateArray().Last();
        return (bag.GetProperty("id").GetGuid(), Assert.Single(PhotoIds(bag)));
    }

    /// <summary>Adds a photo to a bag and returns its id, the bag's last; fails the test if it is refused.</summary>
    public static async Task<Guid> AddPhotoAsync(this HttpClient client, Guid model, Guid bag)
    {
        var response = await client.SendPhotoAsync(model, bag, Jpeg(400, 500));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return PhotoIds(await response.Body(), bag)[^1];
    }

    /// <summary>The model's bags as answered, in their order.</summary>
    public static List<Guid> BagIds(JsonElement bags) =>
        bags.EnumerateArray().Select(bag => bag.GetProperty("id").GetGuid()).ToList();

    /// <summary>The photos of one bag, in the order answered; none when the bag is gone.</summary>
    public static List<Guid> PhotoIds(JsonElement bags, Guid bag) =>
        bags.EnumerateArray()
            .Where(each => each.GetProperty("id").GetGuid() == bag)
            .SelectMany(PhotoIds)
            .ToList();

    private static List<Guid> PhotoIds(JsonElement bag) =>
        bag.GetProperty("photos").EnumerateArray().Select(photo => photo.GetProperty("id").GetGuid()).ToList();
}
