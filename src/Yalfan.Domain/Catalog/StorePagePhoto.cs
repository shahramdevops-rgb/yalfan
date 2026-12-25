using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>Where on the store's first page a photo of the workshop's own stands (task 11.4h, ADR 0087).</summary>
public enum StorePagePlace
{
    /// <summary>The tall photo beside the headline.</summary>
    Top,

    /// <summary>One group's wide photo; which group, <see cref="StorePagePhoto.CategoryId"/> says.</summary>
    Group,

    /// <summary>The first of the workshop's three steps, shown on the story's page too.</summary>
    Cutting,

    Sewing,

    Checking,
}

/// <summary>
/// A photo the workshop put on the store's first page itself, in one of its few places (task 11.4h, ADR 0087).
/// A place has one or none: with none, the top and the groups show the bags' own photos, and the steps their
/// words alone. Its files are kept as a bag's photo's are (ADR 0067), under its <see cref="Entity.Id"/>.
/// </summary>
public sealed class StorePagePhoto : Entity
{
    private StorePagePhoto()
    {
    }

    private StorePagePhoto(Guid id, StorePagePlace place, Guid? categoryId, int width, int height, DateTimeOffset addedAt)
        : base(id)
    {
        Place = place;
        CategoryId = categoryId;
        Width = width;
        Height = height;
        AddedAt = addedAt;
    }

    public StorePagePlace Place { get; private init; }

    /// <summary>The group it stands for, in <see cref="StorePagePlace.Group"/> and nowhere else.</summary>
    public Guid? CategoryId { get; private init; }

    /// <summary>The photo's own width in pixels, the way up it is seen.</summary>
    public int Width { get; private init; }

    public int Height { get; private init; }

    public DateTimeOffset AddedAt { get; private init; }

    /// <summary>
    /// When it was taken off, or another took its place. The row stays for the audit, its files are gone, as
    /// a bag's photo's are (ADR 0067 point 20).
    /// </summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    /// <summary>A photo put in a place. The caller gives the <paramref name="id"/> the files were stored under.</summary>
    public static StorePagePhoto Put(
        Guid id, StorePagePlace place, Guid? categoryId, int width, int height, DateTimeOffset addedAt)
    {
        if (!Enum.IsDefined(place))
        {
            throw new ArgumentOutOfRangeException(nameof(place), place, "Not a place of the store's first page.");
        }

        if (place == StorePagePlace.Group != categoryId is not null)
        {
            throw new ArgumentException("A group's photo names its group, and no other does.", nameof(categoryId));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        return new StorePagePhoto(id, place, categoryId, width, height, addedAt);
    }

    /// <summary>Takes the photo off its place for good; the first time counts.</summary>
    public void Remove(DateTimeOffset at) => RemovedAt ??= at;
}
