using Yalfan.Domain.Catalog;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>The workshop's own photos on the store's first page (task 11.4h, ADR 0087).</summary>
public class StorePagePhotoTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    private static StorePagePhoto Put(StorePagePlace place, Guid? category = null, int width = 1200, int height = 1500) =>
        StorePagePhoto.Put(Guid.CreateVersion7(), place, category, width, height, Now);

    [Fact]
    public void A_groups_photo_names_its_group_and_no_other_does()
    {
        var group = Guid.CreateVersion7();

        Assert.Equal((StorePagePlace.Group, group), (Put(StorePagePlace.Group, group).Place, Put(StorePagePlace.Group, group).CategoryId));
        Assert.Null(Put(StorePagePlace.Top).CategoryId);
        Assert.Throws<ArgumentException>(() => Put(StorePagePlace.Group));
        Assert.Throws<ArgumentException>(() => Put(StorePagePlace.Cutting, group));
        Assert.Throws<ArgumentOutOfRangeException>(() => Put((StorePagePlace)9));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    public void A_photo_has_a_size(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Put(StorePagePlace.Top, width: width, height: height));
    }

    [Fact]
    public void The_first_time_it_is_taken_off_counts()
    {
        var photo = Put(StorePagePlace.Top);
        Assert.Null(photo.RemovedAt);

        photo.Remove(Now);
        photo.Remove(Now.AddDays(1));

        Assert.Equal(Now, photo.RemovedAt);
    }
}
