using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// One photo of one of a model's bags in the store (<see cref="ProductPattern"/>, task 11.4i; ADR 0067),
/// so that choosing a bag in the store brings its photos. The row says which bag it shows and in which
/// place; its files are kept outside the database under its <see cref="Entity.Id"/>.
/// <para>
/// The rules that need the other photos of the same bag take them as an argument, as a model's parts
/// do: a model's photos are read on their own, never joined to its sizes and bags.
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

    private ProductPhoto(
        Guid id,
        Guid productId,
        Guid patternId,
        int width,
        int height,
        IReadOnlyList<ColourFamily> colours,
        int position,
        DateTimeOffset addedAt)
        : base(id)
    {
        ProductId = productId;
        PatternId = patternId;
        Width = width;
        Height = height;
        Colours = colours;
        Position = position;
        AddedAt = addedAt;
    }

    /// <summary>The bag's model, kept on the photo too, so a model's photos are read without its bags.</summary>
    public Guid ProductId { get; private init; }

    public Guid PatternId { get; private init; }

    /// <summary>The photo's own width in pixels, the way up it is seen.</summary>
    public int Width { get; private init; }

    public int Height { get; private init; }

    /// <summary>
    /// The colours guessed from it as it was stored (ADR 0069), most first, up to three; none when it could
    /// not be read for the guess, or was stored before the guess was kept (11.4i). Its bag's colours are its
    /// first photo's: the one usually showing the bag alone on a plain ground, where the guess reads right.
    /// </summary>
    public IReadOnlyList<ColourFamily> Colours { get; private init; } = [];

    /// <summary>
    /// The photo's place among those of its bag, from 1, dragged by the operator; the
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
    /// <paramref name="patternPhotos"/> are the photos the bag has now.
    /// </summary>
    public static Result CheckRoom(IReadOnlyCollection<ProductPhoto> patternPhotos)
    {
        ArgumentNullException.ThrowIfNull(patternPhotos);
        return patternPhotos.Count >= MaxPerPattern ? CatalogErrors.TooManyPhotos : Result.Success();
    }

    /// <summary>
    /// A new photo of <paramref name="pattern"/>, after the others, with the colours guessed from it. The
    /// caller gives the <paramref name="id"/> the files were stored under.
    /// </summary>
    public static Result<ProductPhoto> Add(
        Guid id,
        ProductPattern pattern,
        IReadOnlyCollection<ProductPhoto> patternPhotos,
        int width,
        int height,
        IReadOnlyList<ColourFamily> colours,
        DateTimeOffset addedAt)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(colours);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);

        var room = CheckRoom(patternPhotos);
        if (room.IsFailure)
        {
            return room.Error;
        }

        if (patternPhotos.Any(photo => photo.PatternId != pattern.Id))
        {
            throw new ArgumentException("The photos given are not all of this bag.", nameof(patternPhotos));
        }

        var position = patternPhotos.Select(photo => photo.Position).DefaultIfEmpty(0).Max() + 1;
        return new ProductPhoto(id, pattern.ProductId, pattern.Id, width, height, [.. colours], position, addedAt);
    }

    /// <summary>The photos in the operator's order; the id breaks a tie of two added at the same moment.</summary>
    public static IOrderedEnumerable<ProductPhoto> InOrder(IEnumerable<ProductPhoto> photos) =>
        photos.OrderBy(photo => photo.Position).ThenBy(photo => photo.Id);

    /// <summary>
    /// Puts the photos of one bag in the order they were dragged into, sent as the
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
