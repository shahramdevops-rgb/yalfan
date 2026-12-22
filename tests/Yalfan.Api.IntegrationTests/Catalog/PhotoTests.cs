using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NetVips;
using Yalfan.Application.Catalog;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Catalog;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Catalog.PhotoApi;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// The bags' photos (ADR 0067): put in by the office, made in every size, given to anyone by their
/// address and gone from it once taken off.
/// </summary>
public sealed class PhotoTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _visitor = factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    [Fact]
    public async Task A_phones_photo_comes_out_upright_in_every_size_and_format_without_where_it_was_taken()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, fabric, colour) = await NewModelAsync(office);

        // Held upright: stored 1280 wide and 960 high, seen 960 wide.
        var file = Jpeg(1280, 960, fromAPhone: true);
        Assert.Contains("Exif", Encoding.Latin1.GetString(file), StringComparison.Ordinal);
        var response = await office.SendPhotoAsync(model, fabric, colour, file);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var photo = Assert.Single((await response.Body()).EnumerateArray());
        Assert.Equal((960, 1280), (photo.GetProperty("width").GetInt32(), photo.GetProperty("height").GetInt32()));
        var widths = photo.GetProperty("widths").EnumerateArray().Select(width => width.GetInt32()).ToList();
        Assert.Equal([360, 540, 720, 960], widths);

        var id = photo.GetProperty("id").GetGuid();
        foreach (var width in widths)
        {
            foreach (var (extension, type) in new[] { ("avif", "image/avif"), ("jpg", "image/jpeg") })
            {
                var copy = await _visitor.GetAsync($"/photos/{id}/{width}.{extension}", Cancel);

                Assert.Equal(HttpStatusCode.OK, copy.StatusCode);
                Assert.Equal(type, copy.Content.Headers.ContentType?.MediaType);
                Assert.Equal("public, max-age=31536000, immutable", copy.Headers.CacheControl?.ToString());
                var bytes = await copy.Content.ReadAsByteArrayAsync(Cancel);
                Assert.DoesNotContain("Exif", Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
                using var picture = Image.NewFromBuffer(bytes);
                Assert.Equal(width, picture.Width);
                Assert.True(picture.Height > picture.Width);
            }
        }

        // The original, which still says where, is kept as it was sent and has no address.
        Assert.Equal(file, await File.ReadAllBytesAsync(Path.Combine(factory.PhotosDirectory, id.ToString(), "original.jpg"), Cancel));
        foreach (var address in new[] { "original.jpg", "original", "0.jpg", "361.avif", "360.png" })
        {
            Assert.False((await _visitor.GetAsync($"/photos/{id}/{address}", Cancel)).IsSuccessStatusCode, address);
        }
    }

    [Fact]
    public async Task A_picture_cut_out_with_no_ground_gets_a_white_one()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, fabric, colour) = await NewModelAsync(office);

        var response = await office.SendPhotoAsync(model, fabric, colour, TransparentPng(400, 500));

        var id = Assert.Single(PhotoIds(await response.Body(), fabric, colour));
        using var picture = Image.NewFromBuffer(await _visitor.GetByteArrayAsync($"/photos/{id}/400.jpg", Cancel));
        Assert.All(picture.Getpoint(200, 250), value => Assert.Equal(255, value));
    }

    [Fact]
    public async Task Each_fabric_and_colour_has_photos_and_an_order_of_its_own()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, fabric, black) = await NewModelAsync(office);
        var brown = await office.CreateColourAsync();
        await office.PostAsJsonAsync($"/panel/catalog/products/{model}/variants", new { variants = new[] { new { fabricId = fabric, colourId = brown } } }, Cancel);
        var first = await office.AddPhotoAsync(model, fabric, black);
        var second = await office.AddPhotoAsync(model, fabric, black);
        var other = await office.AddPhotoAsync(model, fabric, brown);

        var dragged = await ReorderAsync(office, model, fabric, black, second, first);

        Assert.Equal(HttpStatusCode.OK, dragged.StatusCode);
        var photos = await (await office.GetAsync($"/panel/catalog/products/{model}/photos", Cancel)).Body();
        Assert.Equal([second, first], PhotoIds(photos, fabric, black));
        Assert.Equal([other], PhotoIds(photos, fabric, brown));

        // One that leaves a photo out, or names another colour's, was made from an old copy.
        foreach (var outdated in new[] { new[] { first }, [first, second, other] })
        {
            var refused = await ReorderAsync(office, model, fabric, black, outdated);
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("catalog.photo_order_outdated", await refused.ErrorCode());
        }
    }

    [Fact]
    public async Task A_photo_taken_off_is_gone_from_its_address_and_from_the_disk()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, fabric, colour) = await NewModelAsync(office);
        var (another, _, _) = await NewModelAsync(office);
        var kept = await office.AddPhotoAsync(model, fabric, colour);
        var removed = await office.AddPhotoAsync(model, fabric, colour);

        // Only through its own model.
        Assert.Equal(HttpStatusCode.NotFound, (await office.DeleteAsync($"/panel/catalog/products/{another}/photos/{removed}", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _visitor.GetAsync($"/photos/{removed}/360.jpg", Cancel)).StatusCode);

        var response = await office.DeleteAsync($"/panel/catalog/products/{model}/photos/{removed}", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([kept], PhotoIds(await response.Body(), fabric, colour));
        var gone = await _visitor.GetAsync($"/photos/{removed}/360.jpg", Cancel);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal("no-store", gone.Headers.CacheControl?.ToString());
        Assert.False(Directory.Exists(Path.Combine(factory.PhotosDirectory, removed.ToString())));

        var again = await office.DeleteAsync($"/panel/catalog/products/{model}/photos/{removed}", Cancel);
        Assert.Equal("catalog.photo_not_found", await again.ErrorCode());
    }

    [Fact]
    public async Task A_file_that_is_not_a_whole_picture_is_refused_and_leaves_nothing()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, fabric, colour) = await NewModelAsync(office);
        var before = Folders();
        var whole = Jpeg(800, 1000);
        byte[][] files =
        [
            [],
            "a letter, not a picture"u8.ToArray(),
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"900\" height=\"900\"/>"u8.ToArray(),
            whole[..(whole.Length / 2)],
            whole[..(whole.Length * 9 / 10)],
            [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3],
        ];

        foreach (var file in files)
        {
            var refused = await office.SendPhotoAsync(model, fabric, colour, file);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal("catalog.photo_unreadable", await refused.ErrorCode());
        }

        var heavy = await office.SendPhotoAsync(model, fabric, colour, new byte[(25 * 1024 * 1024) + 1]);
        Assert.Equal("catalog.photo_too_large", await heavy.ErrorCode());

        Assert.Equal(before, Folders());
        Assert.Empty((await (await office.GetAsync($"/panel/catalog/products/{model}/photos", Cancel)).Body()).EnumerateArray());

        int Folders() => Directory.Exists(factory.PhotosDirectory) ? Directory.GetDirectories(factory.PhotosDirectory, "*.making").Length : 0;
    }

    [Fact]
    public async Task Only_a_fabric_and_colour_the_model_is_made_in_takes_photos_and_only_twelve()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, fabric, colour) = await NewModelAsync(office);

        var notMade = await office.SendPhotoAsync(model, fabric, await office.CreateColourAsync(), Jpeg(400, 500));
        Assert.Equal("catalog.pattern_not_found", await notMade.ErrorCode());
        var noModel = await office.SendPhotoAsync(Guid.NewGuid(), fabric, colour, Jpeg(400, 500));
        Assert.Equal("catalog.product_not_found", await noModel.ErrorCode());
        Assert.Equal(HttpStatusCode.NotFound, (await office.GetAsync($"/panel/catalog/products/{Guid.NewGuid()}/photos", Cancel)).StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var photos = new List<ProductPhoto>();
            while (photos.Count < ProductPhoto.MaxPerPattern)
            {
                photos.Add(ProductPhoto.Add(Guid.CreateVersion7(), photos, model, fabric, colour, 400, 500, factory.Time.GetUtcNow()).Value);
            }

            db.ProductPhotos.AddRange(photos);
            await db.SaveChangesAsync(Cancel);
        }

        var full = await office.SendPhotoAsync(model, fabric, colour, Jpeg(400, 500));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, full.StatusCode);
        Assert.Equal("catalog.too_many_photos", await full.ErrorCode());
    }

    [Fact]
    public async Task One_no_longer_made_takes_no_new_photo_but_keeps_those_it_has()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var (model, fabric, colour) = await NewModelAsync(office);
        var kept = await office.AddPhotoAsync(model, fabric, colour);
        var bag = (await (await office.GetAsync($"/panel/catalog/products/{model}", Cancel)).Body())
            .GetProperty("variants")[0].GetProperty("id").GetGuid();

        // The bag switched off, then the colour itself.
        foreach (var switched in new[] { $"products/{model}/variants/{bag}", $"colours/{colour}" })
        {
            Assert.True((await office.PostAsync($"/panel/catalog/{switched}/deactivate", null, Cancel)).IsSuccessStatusCode, switched);

            var refused = await office.SendPhotoAsync(model, fabric, colour, Jpeg(400, 500));

            Assert.Equal("catalog.pattern_not_found", await refused.ErrorCode());
            Assert.True((await office.PostAsync($"/panel/catalog/{switched}/activate", null, Cancel)).IsSuccessStatusCode, switched);
        }

        var photos = await (await office.GetAsync($"/panel/catalog/products/{model}/photos", Cancel)).Body();
        Assert.Equal([kept], PhotoIds(photos, fabric, colour));
        await office.AddPhotoAsync(model, fabric, colour);
    }

    [Fact]
    public async Task The_check_the_stack_runs_makes_a_photo_here_and_leaves_nothing()
    {
        Assert.Equal(10, await PhotoCheck.RunAsync(factory.Services, Cancel));
    }

    /// <summary>
    /// Two of the workshop's own photos, made small (ADR 0069): a bag alone on a plain ground, the kind the
    /// guess reads right. Only the colours a buyer would surely say are held, since the guess names up to
    /// three and the third may change with its edges.
    /// </summary>
    [Theory]
    [InlineData("backpack.jpg", new[] { ColourFamily.Pink })]
    [InlineData("kilim.jpg", new[] { ColourFamily.Red, ColourFamily.Brown })]
    public async Task The_colours_of_a_bag_are_guessed_as_its_photo_is_stored(string photo, ColourFamily[] surely)
    {
        var files = factory.Services.GetRequiredService<IPhotoFiles>();
        var id = Guid.CreateVersion7();

        try
        {
            var picture = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Catalog", "Photos", photo), Cancel);
            var saved = await files.SaveAsync(id, picture, Cancel);

            Assert.True(saved.IsSuccess);
            Assert.InRange(saved.Value.Colours.Count, surely.Length, PhotoColours.MostColours);
            Assert.All(surely, colour => Assert.Contains(colour, saved.Value.Colours));
        }
        finally
        {
            files.Remove(id);
        }
    }

    [Fact]
    public async Task A_grey_photo_and_a_sixteen_bit_one_with_transparency_are_kept_and_their_colours_guessed()
    {
        // One band of grey; and four bands of sixteen bits, a brown with an alpha channel.
        using var noise = Image.Gaussnoise(400, 500, sigma: 40, mean: 128);
        using var grey = noise.Cast(Enums.BandFormat.Uchar);
        using var brown = Image.Black(400, 500).NewFromImage(30000, 15000, 5000, 65535);
        using var deep = brown.Cast(Enums.BandFormat.Ushort).Copy(interpretation: Enums.Interpretation.Rgb16);
        var files = factory.Services.GetRequiredService<IPhotoFiles>();

        foreach (var picture in new[] { grey.JpegsaveBuffer(), deep.PngsaveBuffer(bitdepth: 16) })
        {
            var id = Guid.CreateVersion7();
            try
            {
                var saved = await files.SaveAsync(id, picture, Cancel);

                Assert.True(saved.IsSuccess);
                Assert.NotEmpty(saved.Value.Colours);
            }
            finally
            {
                files.Remove(id);
            }
        }
    }

    private static async Task<(Guid Model, Guid Fabric, Guid Colour)> NewModelAsync(HttpClient office)
    {
        var fabric = await office.CreateFabricAsync();
        var colour = await office.CreateColourAsync();
        var (id, _) = await office.CreateProductAsync(new
        {
            name = CatalogApi.UniqueName("کیف"),
            variants = new[] { new { fabricId = fabric, colourId = colour } },
        });
        return (id, fabric, colour);
    }

    private static Task<HttpResponseMessage> ReorderAsync(HttpClient office, Guid model, Guid fabric, Guid colour, params Guid[] photoIds) =>
        office.PutAsJsonAsync($"/panel/catalog/products/{model}/photos/order", new { fabricId = fabric, colourId = colour, photoIds }, Cancel);
}
