using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>The photos of a model's bags in the store (ADR 0067, task 11.4i).</summary>
public class ProductPhotoTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly ProductPattern Bag = ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now);

    private static Result<ProductPhoto> Add(IReadOnlyCollection<ProductPhoto> others) =>
        ProductPhoto.Add(Guid.CreateVersion7(), Bag, others, 3024, 4032, [ColourFamily.Navy, ColourFamily.Pink], Now);

    private static List<ProductPhoto> Photos(int count)
    {
        var photos = new List<ProductPhoto>();
        for (var index = 0; index < count; index++)
        {
            photos.Add(Add(photos).Value);
        }

        return photos;
    }

    [Theory]
    [InlineData(4032, new[] { 360, 540, 720, 1080, 1440, 2160 })]
    [InlineData(2160, new[] { 360, 540, 720, 1080, 1440, 2160 })]
    [InlineData(1280, new[] { 360, 540, 720, 1080, 1280 })]
    [InlineData(1100, new[] { 360, 540, 720, 1100 })]
    [InlineData(960, new[] { 360, 540, 720, 960 })]
    [InlineData(200, new[] { 200 })]
    public void A_photo_is_made_in_the_steps_under_its_width_and_its_own_never_larger(int width, int[] widths)
    {
        Assert.Equal(widths, ProductPhoto.WidthsOf(width));
    }

    [Fact]
    public void A_new_photo_goes_after_the_others_even_when_one_before_it_was_taken_off()
    {
        var photos = Photos(3);
        Assert.Equal([1, 2, 3], photos.Select(photo => photo.Position));

        photos.RemoveAt(1);

        Assert.Equal(4, Add(photos).Value.Position);
    }

    [Fact]
    public void A_photo_is_of_its_bags_model_and_keeps_the_colours_guessed_from_it()
    {
        var photo = Add([]).Value;

        Assert.Equal((Model, Bag.Id), (photo.ProductId, photo.PatternId));
        Assert.Equal([ColourFamily.Navy, ColourFamily.Pink], photo.Colours);
    }

    [Fact]
    public void A_bag_takes_twelve_photos_and_no_more()
    {
        var photos = Photos(ProductPhoto.MaxPerPattern);

        Assert.Equal(CatalogErrors.TooManyPhotos, Add(photos).Error);
        Assert.Equal(CatalogErrors.TooManyPhotos, ProductPhoto.CheckRoom(photos).Error);
        Assert.True(ProductPhoto.CheckRoom(Photos(ProductPhoto.MaxPerPattern - 1)).IsSuccess);
    }

    [Fact]
    public void Photos_of_another_bag_are_never_taken_for_this_ones()
    {
        var photos = Photos(1);
        var another = ProductPattern.Create(Guid.CreateVersion7(), [Bag], Model, Now);

        Assert.Throws<ArgumentException>(() =>
            ProductPhoto.Add(Guid.CreateVersion7(), another, photos, 100, 100, [], Now));
    }

    [Fact]
    public void They_are_put_in_the_order_they_were_dragged_into()
    {
        var photos = Photos(3);
        Guid[] dragged = [photos[2].Id, photos[0].Id, photos[1].Id];

        Assert.True(ProductPhoto.Reorder(photos, dragged).IsSuccess);

        Assert.Equal(dragged, ProductPhoto.InOrder(photos).Select(photo => photo.Id));
    }

    [Fact]
    public void An_order_made_from_an_old_copy_changes_nothing()
    {
        var photos = Photos(3);
        var before = photos.Select(photo => photo.Id).ToList();

        Assert.Equal(CatalogErrors.PhotoOrderOutdated, ProductPhoto.Reorder(photos, [before[1], before[0]]).Error);
        Assert.Equal(CatalogErrors.PhotoOrderOutdated, ProductPhoto.Reorder(photos, [before[1], before[0], before[0]]).Error);
        Assert.Equal(CatalogErrors.PhotoOrderOutdated, ProductPhoto.Reorder(photos, [before[1], before[0], Guid.NewGuid()]).Error);
        Assert.Equal(before, ProductPhoto.InOrder(photos).Select(photo => photo.Id));
    }

    [Fact]
    public void Taking_a_photo_off_is_recorded_once()
    {
        var photo = Photos(1)[0];
        Assert.Null(photo.RemovedAt);

        photo.Remove(Now);
        photo.Remove(Now.AddDays(1));

        Assert.Equal(Now, photo.RemovedAt);
    }
}
