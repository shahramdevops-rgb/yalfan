using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using NetVips;
using Npgsql;
using Yalfan.Api.IntegrationTests.App;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Application.Catalog;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Catalog;
using Yalfan.Infrastructure.Persistence;
using Yalfan.Infrastructure.Persistence.Encryption;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;
using static Yalfan.Api.IntegrationTests.Catalog.PhotoApi;

namespace Yalfan.Api.IntegrationTests.Catalog;

/// <summary>
/// The bags' photos (ADR 0067) and the store's bags they make (task 11.4i): put in by the office, made in
/// every size, given to anyone by their address and gone from it once taken off.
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
        var model = await NewModelAsync(office);

        // Held upright: stored 1280 wide and 960 high, seen 960 wide.
        var file = Jpeg(1280, 960, fromAPhone: true);
        Assert.Contains("Exif", Encoding.Latin1.GetString(file), StringComparison.Ordinal);
        var response = await office.SendPhotoAsync(model, bag: null, file);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bag = Assert.Single((await response.Body()).EnumerateArray());
        var photo = Assert.Single(bag.GetProperty("photos").EnumerateArray());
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
        var model = await NewModelAsync(office);

        var response = await office.SendPhotoAsync(model, bag: null, TransparentPng(400, 500));

        var bags = await response.Body();
        var id = Assert.Single(PhotoIds(bags, Assert.Single(BagIds(bags))));
        using var picture = Image.NewFromBuffer(await _visitor.GetByteArrayAsync($"/photos/{id}/400.jpg", Cancel));
        Assert.All(picture.Getpoint(200, 250), value => Assert.Equal(255, value));
    }

    [Fact]
    public async Task Each_photo_without_a_bag_makes_a_new_one_numbered_after_the_others()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);

        var (first, _) = await office.NewBagAsync(model);
        var (second, _) = await office.NewBagAsync(model);

        var bags = await (await office.GetAsync($"/panel/catalog/products/{model}/patterns", Cancel)).Body();
        Assert.Equal([first, second], BagIds(bags));
        Assert.Equal([1, 2], bags.EnumerateArray().Select(bag => bag.GetProperty("number").GetInt32()));
        Assert.All(bags.EnumerateArray(), bag => Assert.Equal(JsonValueKind.Null, bag.GetProperty("fabricId").ValueKind));
    }

    [Fact]
    public async Task Each_bag_has_photos_and_an_order_of_its_own()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var (bag, first) = await office.NewBagAsync(model);
        var second = await office.AddPhotoAsync(model, bag);
        var (otherBag, other) = await office.NewBagAsync(model);

        var dragged = await ReorderAsync(office, model, bag, second, first);

        Assert.Equal(HttpStatusCode.OK, dragged.StatusCode);
        var photos = await (await office.GetAsync($"/panel/catalog/products/{model}/patterns", Cancel)).Body();
        Assert.Equal([second, first], PhotoIds(photos, bag));
        Assert.Equal([other], PhotoIds(photos, otherBag));

        // One that leaves a photo out, or names another bag's, was made from an old copy.
        foreach (var outdated in new[] { new[] { first }, [first, second, other] })
        {
            var refused = await ReorderAsync(office, model, bag, outdated);
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("catalog.photo_order_outdated", await refused.ErrorCode());
        }
    }

    [Fact]
    public async Task A_photo_taken_off_is_gone_from_its_address_and_from_the_disk()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var another = await NewModelAsync(office);
        var (bag, kept) = await office.NewBagAsync(model);
        var removed = await office.AddPhotoAsync(model, bag);

        // Only through its own model.
        Assert.Equal(HttpStatusCode.NotFound, (await office.DeleteAsync($"/panel/catalog/products/{another}/photos/{removed}", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _visitor.GetAsync($"/photos/{removed}/360.jpg", Cancel)).StatusCode);

        var response = await office.DeleteAsync($"/panel/catalog/products/{model}/photos/{removed}", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([kept], PhotoIds(await response.Body(), bag));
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
        var model = await NewModelAsync(office);
        var (bag, kept) = await office.NewBagAsync(model);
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

        // Neither a new bag nor one more photo of the bag there is.
        foreach (var (file, to) in files.SelectMany(file => new[] { (file, (Guid?)null), (file, bag) }))
        {
            var refused = await office.SendPhotoAsync(model, to, file);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal("catalog.photo_unreadable", await refused.ErrorCode());
        }

        var heavy = await office.SendPhotoAsync(model, bag: null, new byte[(25 * 1024 * 1024) + 1]);
        Assert.Equal("catalog.photo_too_large", await heavy.ErrorCode());

        Assert.Equal(before, Folders());
        var bags = await (await office.GetAsync($"/panel/catalog/products/{model}/patterns", Cancel)).Body();
        Assert.Equal([bag], BagIds(bags));
        Assert.Equal([kept], PhotoIds(bags, bag));

        int Folders() => Directory.Exists(factory.PhotosDirectory) ? Directory.GetDirectories(factory.PhotosDirectory, "*.making").Length : 0;
    }

    [Fact]
    public async Task Only_a_bag_of_the_model_takes_photos_and_only_twelve()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var another = await NewModelAsync(office);
        var (bag, _) = await office.NewBagAsync(model);
        var (othersBag, _) = await office.NewBagAsync(another);

        foreach (var notOfIt in new[] { othersBag, Guid.NewGuid() })
        {
            var refused = await office.SendPhotoAsync(model, notOfIt, Jpeg(400, 500));
            Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
            Assert.Equal("catalog.pattern_not_found", await refused.ErrorCode());
        }

        var noModel = await office.SendPhotoAsync(Guid.NewGuid(), bag: null, Jpeg(400, 500));
        Assert.Equal("catalog.product_not_found", await noModel.ErrorCode());
        Assert.Equal(HttpStatusCode.NotFound, (await office.GetAsync($"/panel/catalog/products/{Guid.NewGuid()}/patterns", Cancel)).StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var pattern = await db.ProductPatterns.SingleAsync(each => each.Id == bag, Cancel);
            var photos = await db.ProductPhotos.Where(photo => photo.PatternId == bag).ToListAsync(Cancel);
            var added = new List<ProductPhoto>();
            while (photos.Count + added.Count < ProductPhoto.MaxPerPattern)
            {
                added.Add(ProductPhoto.Add(Guid.CreateVersion7(), pattern, [.. photos, .. added], 400, 500, [], factory.Time.GetUtcNow()).Value);
            }

            db.ProductPhotos.AddRange(added);
            await db.SaveChangesAsync(Cancel);
        }

        var full = await office.SendPhotoAsync(model, bag, Jpeg(400, 500));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, full.StatusCode);
        Assert.Equal("catalog.too_many_photos", await full.ErrorCode());
    }

    [Fact]
    public async Task A_bag_whose_last_photo_is_taken_off_is_gone_and_its_number_is_never_given_again()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var (gone, photo) = await office.NewBagAsync(model);

        var response = await office.DeleteAsync($"/panel/catalog/products/{model}/photos/{photo}", Cancel);

        Assert.Empty((await response.Body()).EnumerateArray());
        var refused = await office.SendPhotoAsync(model, gone, Jpeg(400, 500));
        Assert.Equal("catalog.pattern_not_found", await refused.ErrorCode());
        Assert.Equal("catalog.pattern_not_found", await (await SetFabricAsync(office, model, gone, null)).ErrorCode());
        Assert.Equal("catalog.pattern_not_found", await (await SetPrintsAsync(office, model, gone)).ErrorCode());

        var (next, _) = await office.NewBagAsync(model);
        var bag = Assert.Single((await (await office.GetAsync($"/panel/catalog/products/{model}/patterns", Cancel)).Body()).EnumerateArray());
        Assert.Equal((next, 2), (bag.GetProperty("id").GetGuid(), bag.GetProperty("number").GetInt32()));
    }

    [Fact]
    public async Task A_bag_is_said_to_be_of_a_fabric_on_the_list_or_of_none()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var (bag, _) = await office.NewBagAsync(model);
        var suede = await office.CreateFabricAsync();
        var canvas = await office.CreateFabricAsync();

        var set = await SetFabricAsync(office, model, bag, suede);

        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal(suede, Assert.Single((await set.Body()).EnumerateArray()).GetProperty("fabricId").GetGuid());

        // One switched off since stays, but is not chosen anew; one not on the list never is.
        Assert.True((await office.PostAsync($"/panel/catalog/fabrics/{suede}/deactivate", null, Cancel)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SetFabricAsync(office, model, bag, suede)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SetFabricAsync(office, model, bag, canvas)).StatusCode);
        var inactive = await SetFabricAsync(office, model, bag, suede);
        Assert.Equal("catalog.fabric_inactive", await inactive.ErrorCode());
        Assert.Equal("catalog.fabric_not_found", await (await SetFabricAsync(office, model, bag, Guid.NewGuid())).ErrorCode());

        var none = await SetFabricAsync(office, model, bag, null);
        Assert.Equal(JsonValueKind.Null, Assert.Single((await none.Body()).EnumerateArray()).GetProperty("fabricId").ValueKind);
    }

    [Fact]
    public async Task A_bag_has_up_to_three_prints_of_the_list_or_none()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var (bag, _) = await office.NewBagAsync(model);
        // In the order they are answered in, since two ids made in the same millisecond are in none.
        Guid[] prints = [await office.CreatePrintAsync(), await office.CreatePrintAsync(), await office.CreatePrintAsync(), await office.CreatePrintAsync()];
        Array.Sort(prints);
        var (kilim, leopard, tile, paisley) = (prints[0], prints[1], prints[2], prints[3]);

        var made = Assert.Single((await (await office.GetAsync($"/panel/catalog/products/{model}/patterns", Cancel)).Body()).EnumerateArray());
        Assert.Empty(PrintsOf(made));

        // One named twice is that print once.
        var set = await SetPrintsAsync(office, model, bag, leopard, kilim, kilim);
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal([kilim, leopard], PrintsOf(Assert.Single((await set.Body()).EnumerateArray())));

        var four = await SetPrintsAsync(office, model, bag, kilim, leopard, tile, paisley);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, four.StatusCode);
        Assert.Equal("catalog.too_many_prints", await four.ErrorCode());

        // One switched off since stays, but is not chosen anew; one not on the list never is, and a refusal
        // changes nothing.
        Assert.True((await office.PostAsync($"/panel/catalog/prints/{kilim}/deactivate", null, Cancel)).IsSuccessStatusCode);
        Assert.Equal("catalog.print_not_found", await (await SetPrintsAsync(office, model, bag, kilim, Guid.NewGuid())).ErrorCode());
        var three = await SetPrintsAsync(office, model, bag, kilim, leopard, tile);
        Assert.Equal([kilim, leopard, tile], PrintsOf(Assert.Single((await three.Body()).EnumerateArray())));
        Assert.Equal([leopard], PrintsOf(Assert.Single((await (await SetPrintsAsync(office, model, bag, leopard)).Body()).EnumerateArray())));
        Assert.Equal("catalog.print_inactive", await (await SetPrintsAsync(office, model, bag, leopard, kilim)).ErrorCode());

        // Empty is none; missing is a request made wrong.
        var missing = await office.PutAsJsonAsync($"/panel/catalog/products/{model}/patterns/{bag}/prints", new { }, Cancel);
        Assert.Equal("validation.required", await missing.FieldCodeAsync("printIds"));
        Assert.Empty(PrintsOf(Assert.Single((await (await SetPrintsAsync(office, model, bag)).Body()).EnumerateArray())));
    }

    [Fact]
    public async Task A_bag_left_with_more_prints_by_two_saves_at_once_is_put_right_by_taking_them_off()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var (bag, _) = await office.NewBagAsync(model);
        Guid[] prints = [await office.CreatePrintAsync(), await office.CreatePrintAsync(), await office.CreatePrintAsync(), await office.CreatePrintAsync(), await office.CreatePrintAsync()];
        Array.Sort(prints);
        Assert.True((await SetPrintsAsync(office, model, bag, prints[0], prints[1], prints[2])).IsSuccessStatusCode);

        // What another's save in the same instant leaves: its own print beside the three.
        await using (var connection = new NpgsqlConnection(factory.ConnectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = new NpgsqlCommand("INSERT INTO product_pattern_prints (pattern_id, print_id) SELECT @bag, unnest(@others)", connection);
            command.Parameters.AddWithValue("bag", bag);
            command.Parameters.AddWithValue("others", prints[3..]);
            Assert.Equal(2, await command.ExecuteNonQueryAsync(Cancel));
        }

        // One off still leaves four, and is not refused; one put on in its place is.
        Assert.Equal(prints[1..], PrintsOf(Assert.Single((await (await SetPrintsAsync(office, model, bag, prints[1..])).Body()).EnumerateArray())));
        Assert.Equal("catalog.too_many_prints", await (await SetPrintsAsync(office, model, bag, prints[..4])).ErrorCode());
        Assert.Equal(prints[2..], PrintsOf(Assert.Single((await (await SetPrintsAsync(office, model, bag, prints[2..])).Body()).EnumerateArray())));
    }

    [Fact]
    public async Task Only_staff_say_a_bags_prints_and_only_of_a_bag_of_that_model()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var (bag, _) = await office.NewBagAsync(model);
        var kilim = await office.CreatePrintAsync();
        using var contractor = await factory.NewAppContractorAsync(office);
        using var visitor = factory.CreateBrowserClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await SetPrintsAsync(contractor.App, model, bag, kilim)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SetPrintsAsync(visitor, model, bag, kilim)).StatusCode);

        var other = await NewModelAsync(office);
        Assert.Equal("catalog.pattern_not_found", await (await SetPrintsAsync(office, other, bag, kilim)).ErrorCode());
        Assert.Equal("catalog.product_not_found", await (await SetPrintsAsync(office, Guid.NewGuid(), bag, kilim)).ErrorCode());

        var bags = await (await office.GetAsync($"/panel/catalog/products/{model}/patterns", Cancel)).Body();
        Assert.Empty(PrintsOf(Assert.Single(bags.EnumerateArray())));
    }

    [Fact]
    public async Task Only_staff_say_a_bag_is_sold_out_and_only_a_bag_of_that_model()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var (bag, _) = await office.NewBagAsync(model);
        var (beside, _) = await office.NewBagAsync(model);
        using var contractor = await factory.NewAppContractorAsync(office);
        using var visitor = factory.CreateBrowserClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await MarkAsync(contractor.App, model, bag, "sold-out")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await MarkAsync(visitor, model, bag, "sold-out")).StatusCode);
        Assert.Equal("catalog.pattern_not_found", await (await MarkAsync(office, await NewModelAsync(office), bag, "sold-out")).ErrorCode());
        Assert.Equal("catalog.product_not_found", await (await MarkAsync(office, Guid.NewGuid(), bag, "sold-out")).ErrorCode());
        var bags = await (await office.GetAsync($"/panel/catalog/products/{model}/patterns", Cancel)).Body();
        Assert.Equal("No No", SoldOut(bags));

        var sold = await MarkAsync(office, model, bag, "sold-out");
        Assert.Equal(HttpStatusCode.OK, sold.StatusCode);
        Assert.Equal("Yes No", SoldOut(await sold.Body()));
        Assert.Equal("Yes Yes", SoldOut(await (await MarkAsync(office, model, beside, "sold-out")).Body()));
        Assert.Equal("No Yes", SoldOut(await (await MarkAsync(office, model, bag, "available")).Body()));

        static Task<HttpResponseMessage> MarkAsync(HttpClient client, Guid model, Guid bag, string mark) =>
            client.PostAsync($"/panel/catalog/products/{model}/patterns/{bag}/mark-{mark}", null, Cancel);
        static string SoldOut(JsonElement bags) =>
            string.Join(' ', bags.EnumerateArray().Select(each => each.GetProperty("isSoldOut").GetBoolean() ? "Yes" : "No"));
    }

    [Fact]
    public async Task A_wrong_colour_is_put_right_kept_through_a_new_guess_and_the_guess_again_is_no_correction()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var kilim = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Catalog", "Photos", "kilim.jpg"), Cancel);
        var made = Assert.Single((await (await office.SendPhotoAsync(model, bag: null, kilim)).Body()).EnumerateArray());
        var bag = made.GetProperty("id").GetGuid();
        var kilimPhoto = made.GetProperty("photos").EnumerateArray().Single().GetProperty("id").GetGuid();
        var guessed = ColoursOf(made);
        Assert.Contains("red", guessed);
        Assert.False(made.GetProperty("coloursChosen").GetBoolean());

        var putRight = Assert.Single((await (await SetColoursAsync(office, model, bag, "navy", "pink")).Body()).EnumerateArray());
        Assert.Equal(["navy", "pink"], ColoursOf(putRight));
        Assert.True(putRight.GetProperty("coloursChosen").GetBoolean());

        // Another photo dragged first brings its own guess, which does not undo him.
        var grey = await office.AddPhotoAsync(model, bag);
        var dragged = Assert.Single((await (await ReorderAsync(office, model, bag, grey, kilimPhoto)).Body()).EnumerateArray());
        Assert.Equal(["navy", "pink"], ColoursOf(dragged));

        // The guess's own colours again, in any order, once the kilim is first again: no correction left.
        await ReorderAsync(office, model, bag, kilimPhoto, grey);
        var again = Assert.Single((await (await SetColoursAsync(office, model, bag, [.. Enumerable.Reverse(guessed)])).Body()).EnumerateArray());
        Assert.Equal(guessed, ColoursOf(again));
        Assert.False(again.GetProperty("coloursChosen").GetBoolean());

        // None of the thirteen is a correction too.
        var none = Assert.Single((await (await SetColoursAsync(office, model, bag)).Body()).EnumerateArray());
        Assert.Empty(ColoursOf(none));
        Assert.True(none.GetProperty("coloursChosen").GetBoolean());
    }

    [Fact]
    public async Task A_bags_colours_are_at_most_three_each_once_of_the_thirteen_and_only_of_a_bag_it_has()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var (bag, photo) = await office.NewBagAsync(model);

        var four = await SetColoursAsync(office, model, bag, "red", "brown", "cream", "black");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, four.StatusCode);
        Assert.Equal("catalog.too_many_colours", await four.ErrorCode());
        Assert.Equal("catalog.colours_repeated", await (await SetColoursAsync(office, model, bag, "red", "red")).ErrorCode());
        Assert.Equal("request.malformed", await (await SetColoursAsync(office, model, bag, "gold")).ErrorCode());
        var missing = await office.PutAsJsonAsync($"/panel/catalog/products/{model}/patterns/{bag}/colours", new { }, Cancel);
        Assert.Equal("validation.required", await missing.FieldCodeAsync("colours"));

        var other = await NewModelAsync(office);
        Assert.Equal("catalog.pattern_not_found", await (await SetColoursAsync(office, other, bag, "red")).ErrorCode());
        Assert.Equal("catalog.product_not_found", await (await SetColoursAsync(office, Guid.NewGuid(), bag, "red")).ErrorCode());

        // Nothing refused was kept; and a bag whose last photo is taken off is gone.
        var bags = await (await office.GetAsync($"/panel/catalog/products/{model}/patterns", Cancel)).Body();
        Assert.False(Assert.Single(bags.EnumerateArray()).GetProperty("coloursChosen").GetBoolean());
        await office.DeleteAsync($"/panel/catalog/products/{model}/photos/{photo}", Cancel);
        Assert.Equal("catalog.pattern_not_found", await (await SetColoursAsync(office, model, bag, "red")).ErrorCode());
    }

    [Fact]
    public async Task The_colours_guessed_are_kept_with_each_photo()
    {
        using var office = await factory.CreateClientAsAsync(Role.Operator);
        var model = await NewModelAsync(office);
        var picture = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Catalog", "Photos", "kilim.jpg"), Cancel);

        var response = await office.SendPhotoAsync(model, bag: null, picture);

        var bags = await response.Body();
        var id = Assert.Single(PhotoIds(bags, Assert.Single(BagIds(bags))));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var photo = await db.ProductPhotos.AsNoTracking().SingleAsync(each => each.Id == id, Cancel);
        Assert.Contains(ColourFamily.Red, photo.Colours);
    }

    [Fact]
    public async Task The_check_the_stack_runs_makes_a_photo_here_and_leaves_nothing()
    {
        var check = await PhotoCheck.RunAsync(factory.Services, keep: false, Cancel);

        Assert.Equal(10, check.Copies);
        Assert.Null(factory.Services.GetRequiredService<IPhotoFiles>().Find(check.Id, 360, PhotoFormat.Jpeg));
    }

    [Fact]
    public async Task The_check_keeps_its_photo_when_asked_for_the_backups_check()
    {
        var files = factory.Services.GetRequiredService<IPhotoFiles>();

        var check = await PhotoCheck.RunAsync(factory.Services, keep: true, Cancel);
        try
        {
            Assert.NotNull(files.Find(check.Id, 1200, PhotoFormat.Avif));
        }
        finally
        {
            files.Remove(check.Id);
        }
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

    [Fact]
    public async Task The_bags_migration_makes_one_bag_per_fabric_and_colour_of_the_photos_stored_before_it()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261221160530_AddProductPhotos", Cancel);

        // Model 101: suede and navy first (photo 1), then linen and navy (photos 2 and 3, 3 dragged first),
        // then linen and grey with one photo, taken off. Model 102: one photo.
        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = new NpgsqlCommand(
                """
                INSERT INTO fabrics (id, is_active) VALUES ('0193a9c0-0000-7000-8000-0000000000f1', TRUE), ('0193a9c0-0000-7000-8000-0000000000f2', TRUE);
                INSERT INTO colours (id, is_active) VALUES ('0193a9c0-0000-7000-8000-0000000000c1', TRUE), ('0193a9c0-0000-7000-8000-0000000000c2', TRUE);
                INSERT INTO products (id, number, category_id, is_active, created_at)
                VALUES ('0193a9c0-0000-7000-8000-000000000101', 101, NULL, TRUE, now()), ('0193a9c0-0000-7000-8000-000000000102', 102, NULL, TRUE, now());
                INSERT INTO product_photos (id, product_id, fabric_id, colour_id, position, width, height, added_at, removed_at) VALUES
                ('0193a9c0-0000-7000-8000-000000000a01', '0193a9c0-0000-7000-8000-000000000101', '0193a9c0-0000-7000-8000-0000000000f2', '0193a9c0-0000-7000-8000-0000000000c1', 1, 400, 500, '2026-12-01T10:00:00Z', NULL),
                ('0193a9c0-0000-7000-8000-000000000a02', '0193a9c0-0000-7000-8000-000000000101', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c1', 2, 400, 500, '2026-12-02T10:00:00Z', NULL),
                ('0193a9c0-0000-7000-8000-000000000a03', '0193a9c0-0000-7000-8000-000000000101', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c1', 1, 400, 500, '2026-12-03T10:00:00Z', NULL),
                ('0193a9c0-0000-7000-8000-000000000a04', '0193a9c0-0000-7000-8000-000000000101', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c2', 1, 400, 500, '2026-12-04T10:00:00Z', '2026-12-05T10:00:00Z'),
                ('0193a9c0-0000-7000-8000-000000000a05', '0193a9c0-0000-7000-8000-000000000102', '0193a9c0-0000-7000-8000-0000000000f1', '0193a9c0-0000-7000-8000-0000000000c1', 1, 400, 500, '2026-12-06T10:00:00Z', NULL);
                """,
                connection);
            await command.ExecuteNonQueryAsync(Cancel);
        }

        await migrator.MigrateAsync(cancellationToken: Cancel);

        var model = Guid.Parse("0193a9c0-0000-7000-8000-000000000101");
        var bags = await db.ProductPatterns.AsNoTracking().Where(bag => bag.ProductId == model).OrderBy(bag => bag.Number).ToListAsync(Cancel);
        var photos = await db.ProductPhotos.AsNoTracking().Where(photo => photo.ProductId == model).ToListAsync(Cancel);
        string Photos(int number) => string.Join(
            ',',
            photos.Where(photo => photo.PatternId == bags[number - 1].Id).OrderBy(photo => photo.Position).Select(photo => photo.Id.ToString()[^2..]));

        // Numbered by when their first photo came, each with its fabric, its photos in their order, the
        // one taken off still naming a bag for the history; no colour guessed again.
        Assert.Equal([1, 2, 3], bags.Select(bag => bag.Number));
        Assert.Equal(
            [Guid.Parse("0193a9c0-0000-7000-8000-0000000000f2"), Guid.Parse("0193a9c0-0000-7000-8000-0000000000f1"), Guid.Parse("0193a9c0-0000-7000-8000-0000000000f1")],
            bags.Select(bag => bag.FabricId!.Value));
        Assert.Equal(["01", "03,02", "04"], [Photos(1), Photos(2), Photos(3)]);
        Assert.All(photos, photo => Assert.Empty(photo.Colours));
        var other = Assert.Single(await db.ProductPatterns.AsNoTracking().Where(bag => bag.ProductId != model).ToListAsync(Cancel));
        Assert.Equal(1, other.Number);
    }

    [Fact]
    public async Task Rolling_the_bags_migration_back_refuses_while_a_photo_is_stored()
    {
        var connectionString = await ApiFactory.CreateDatabaseConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, new IbanCipher(new EncryptionOptions { IbanKey = ApiFactory.IbanKey }));
        var migrator = db.GetService<IMigrator>();
        const string Before = "20261221160530_AddProductPhotos";

        // With no photo, as in the tests that roll back over it, it goes back and comes again.
        await migrator.MigrateAsync(cancellationToken: Cancel);
        await migrator.MigrateAsync(Before, Cancel);
        await migrator.MigrateAsync(cancellationToken: Cancel);

        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync(Cancel);
            await using var command = new NpgsqlCommand(
                """
                INSERT INTO products (id, number, category_id, is_active, created_at) VALUES ('0193a9c0-0000-7000-8000-000000000071', 101, NULL, TRUE, now());
                INSERT INTO product_patterns (id, product_id, number, fabric_id, created_at) VALUES ('0193a9c0-0000-7000-8000-000000000072', '0193a9c0-0000-7000-8000-000000000071', 1, NULL, now());
                INSERT INTO product_photos (id, product_id, pattern_id, position, width, height, colours, added_at)
                VALUES ('0193a9c0-0000-7000-8000-000000000073', '0193a9c0-0000-7000-8000-000000000071', '0193a9c0-0000-7000-8000-000000000072', 1, 400, 500, '{Navy}', now());
                """,
                connection);
            await command.ExecuteNonQueryAsync(Cancel);
        }

        // A bag made from its photos has no colour of production's to go back to.
        var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(Before, Cancel));

        Assert.StartsWith("StoreBagsFromPhotos cannot be rolled back", refused.MessageText, StringComparison.Ordinal);
        Assert.Equal(1, await db.ProductPhotos.CountAsync(Cancel));
        Assert.Contains("20261222185632_StoreBagsFromPhotos", await db.Database.GetAppliedMigrationsAsync(Cancel));
    }

    /// <summary>A model with no bag of production: the store's bags come from the photos alone.</summary>
    private static async Task<Guid> NewModelAsync(HttpClient office)
    {
        var (id, _) = await office.CreateProductAsync(new { name = CatalogApi.UniqueName("کیف") });
        return id;
    }

    private static Task<HttpResponseMessage> ReorderAsync(HttpClient office, Guid model, Guid bag, params Guid[] photoIds) =>
        office.PutAsJsonAsync($"/panel/catalog/products/{model}/patterns/{bag}/photos/order", new { photoIds }, Cancel);

    private static Task<HttpResponseMessage> SetFabricAsync(HttpClient office, Guid model, Guid bag, Guid? fabricId) =>
        office.PutAsJsonAsync($"/panel/catalog/products/{model}/patterns/{bag}/fabric", new { fabricId }, Cancel);

    private static Task<HttpResponseMessage> SetPrintsAsync(HttpClient office, Guid model, Guid bag, params Guid[] printIds) =>
        office.PutAsJsonAsync($"/panel/catalog/products/{model}/patterns/{bag}/prints", new { printIds }, Cancel);

    /// <summary>A bag's prints, in the order answered: by id.</summary>
    private static List<Guid> PrintsOf(JsonElement bag) =>
        bag.GetProperty("printIds").EnumerateArray().Select(print => print.GetGuid()).ToList();

    private static Task<HttpResponseMessage> SetColoursAsync(HttpClient office, Guid model, Guid bag, params string[] colours) =>
        office.PutAsJsonAsync($"/panel/catalog/products/{model}/patterns/{bag}/colours", new { colours }, Cancel);

    private static List<string> ColoursOf(JsonElement bag) =>
        bag.GetProperty("colours").EnumerateArray().Select(colour => colour.GetString()!).ToList();
}
