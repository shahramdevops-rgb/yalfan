using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// One photo of a model in one fabric and colour (ADR 0067), so that choosing a colour in the store
/// brings that colour's photos. The row says which bag it shows and in which place; its files are
/// kept outside the database under its <see cref="Entity.Id"/>.
/// <para>
/// The rules that need the other photos of the same fabric and colour take them as an argument, as
/// a model's parts do: a model's photos are read on their own, never joined to its sizes and bags.
/// </para>
/// </summary>
public sealed class ProductPhoto : Entity
{
    /// <summary>More than a bag's page shows well; stops a whole phone's folder dropped by mistake.</summary>
    public const int MaxPerPattern = 12;

    /// <summary>
    /// The widths a photo is made in, in pixels: from a card on a phone (360) to the zoom (2160).
    /// A photo already stored keeps the ones it was made in, so changing this list means making the
    /// stored ones again from their originals.
    /// </summary>
    private static readonly int[] WidthSteps = [360, 540, 720, 1080, 1440, 2160];

    private ProductPhoto()
    {
    }

    private ProductPhoto(Guid id, Guid productId, Guid fabricId, Guid colourId, int width, int height, int position, DateTimeOffset addedAt)
        : base(id)
    {
        ProductId = productId;
        FabricId = fabricId;
        ColourId = colourId;
        Width = width;
        Height = height;
        Position = position;
        AddedAt = addedAt;
    }

    public Guid ProductId { get; private init; }

    public Guid FabricId { get; private init; }

    public Guid ColourId { get; private init; }

    /// <summary>The photo's own width in pixels, the way up it is seen.</summary>
    public int Width { get; private init; }

    public int Height { get; private init; }

    /// <summary>
    /// The photo's place among those of its fabric and colour, from 1, dragged by the operator; the
    /// first is the one on the bag's card. Not unique, for the stages' reason (ADR 0022).
    /// </summary>
    public int Position { get; private set; }

    public DateTimeOffset AddedAt { get; private init; }

    /// <summary>
    /// When it was taken off. The row stays, so the model's history can still say it; its files are
    /// gone, because a photo may show a person who asked for it to be taken away.
    /// </summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    /// <summary>
    /// The widths a photo <paramref name="width"/> pixels wide is made in: every step clearly
    /// smaller than it, then its own width, never more than the largest step. Never enlarged,
    /// because that adds weight and no detail.
    /// </summary>
    public static IReadOnlyList<int> WidthsOf(int width)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);

        var largest = Math.Min(width, WidthSteps[^1]);

        // A step within a tenth of the largest would be one more file that looks the same.
        return [.. WidthSteps.Where(step => step * 10 <= largest * 9), largest];
    }

    /// <summary>
    /// Whether one more photo fits, asked before the file is worked on, which takes seconds.
    /// <paramref name="patternPhotos"/> are the photos the fabric and colour has now.
    /// </summary>
    public static Result CheckRoom(IReadOnlyCollection<ProductPhoto> patternPhotos)
    {
        ArgumentNullException.ThrowIfNull(patternPhotos);
        return patternPhotos.Count >= MaxPerPattern ? CatalogErrors.TooManyPhotos : Result.Success();
    }

    /// <summary>
    /// A new photo, after the others of its fabric and colour. The caller checks that the model is
    /// made in them, because its bags are other rows, and gives the <paramref name="id"/> the files
    /// were stored under.
    /// </summary>
    public static Result<ProductPhoto> Add(
        Guid id,
        IReadOnlyCollection<ProductPhoto> patternPhotos,
        Guid productId,
        Guid fabricId,
        Guid colourId,
        int width,
        int height,
        DateTimeOffset addedAt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);

        var room = CheckRoom(patternPhotos);
        if (room.IsFailure)
        {
            return room.Error;
        }

        if (patternPhotos.Any(photo => photo.ProductId != productId || photo.FabricId != fabricId || photo.ColourId != colourId))
        {
            throw new ArgumentException("The photos given are not all of this fabric and colour.", nameof(patternPhotos));
        }

        var position = patternPhotos.Select(photo => photo.Position).DefaultIfEmpty(0).Max() + 1;
        return new ProductPhoto(id, productId, fabricId, colourId, width, height, position, addedAt);
    }

    /// <summary>The photos in the operator's order; the id breaks a tie of two added at the same moment.</summary>
    public static IOrderedEnumerable<ProductPhoto> InOrder(IEnumerable<ProductPhoto> photos) =>
        photos.OrderBy(photo => photo.Position).ThenBy(photo => photo.Id);

    /// <summary>
    /// Puts the photos of one fabric and colour in the order they were dragged into, sent as the
    /// whole list as for the stages (ADR 0022). One that does not name each of them exactly once was
    /// made from an old copy, and changes nothing.
    /// </summary>
    public static Result Reorder(IReadOnlyCollection<ProductPhoto> patternPhotos, IReadOnlyList<Guid> orderedIds)
    {
        ArgumentNullException.ThrowIfNull(patternPhotos);
        ArgumentNullException.ThrowIfNull(orderedIds);

        var byId = patternPhotos.ToDictionary(photo => photo.Id);
        if (orderedIds.Count != byId.Count
            || orderedIds.Distinct().Count() != orderedIds.Count
            || !orderedIds.All(byId.ContainsKey))
        {
            return CatalogErrors.PhotoOrderOutdated;
        }

        for (var index = 0; index < orderedIds.Count; index++)
        {
            byId[orderedIds[index]].Position = index + 1;
        }

        return Result.Success();
    }

    /// <summary>Takes the photo off the bag for good; the first time counts.</summary>
    public void Remove(DateTimeOffset at) => RemovedAt ??= at;
}
