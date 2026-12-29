using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// One bag of a model as the store sells it: what its photos show (task 11.4i). Colour does not matter in
/// production, and a buyer buys the bag in the photo, so the store's bags come from the photos the workshop
/// puts in. Each is sold in every size of its model.
/// <para>
/// Made by its first photo, so it never exists with none put in; gone from the panel and the store when
/// every photo is taken off, its row kept for the history and its number never given again, since a buyer
/// may have been told it. Its colours are its first photo's guess (<see cref="ProductPhoto.Colours"/>), unless
/// the operator has put a wrong guess right (task 11.4j).
/// </para>
/// </summary>
public sealed class ProductPattern : Entity
{
    /// <summary>
    /// The most prints of one bag (the developer, 1405/10/03), the same as its colours: more would put it before
    /// buyers looking for something else.
    /// </summary>
    public const int MostPrints = 3;

    private readonly List<PatternPrint> _prints = [];

    private ProductPattern()
    {
    }

    private ProductPattern(Guid id, Guid productId, int number, DateTimeOffset createdAt)
        : base(id)
    {
        ProductId = productId;
        Number = number;
        CreatedAt = createdAt;
    }

    public Guid ProductId { get; private init; }

    /// <summary>
    /// Its number in the model, from 1, never reused: the second half of the code a buyer says on the
    /// telephone, «۱۰۹-۲», and of its address in the store. Two made at the same moment cannot share
    /// one: a unique index stops the second, as for production's bags (ADR 0016).
    /// </summary>
    public int Number { get; private init; }

    /// <summary>
    /// What it is made of, or nothing, the store then saying nothing (the developer, 1405/10/01: «اگه چیزی
    /// توش ننوشت ماهم چیزی نمینویسیم»). Picked from the fabric list, so a name is never typed two ways.
    /// </summary>
    public Guid? FabricId { get; private set; }

    /// <summary>
    /// Whether the workshop has said it is sold out (task 11.7b, ADR 0098): the store still shows it, and says so
    /// where it would be put in the cart. Said by a person, since what is in stock is not known until finished bags
    /// are counted (6.6). Of the bag in every size of its model, as its photos are.
    /// </summary>
    public bool IsSoldOut { get; private set; }

    public DateTimeOffset CreatedAt { get; private init; }

    /// <summary>
    /// The colours the operator gave it where the guess was wrong (task 11.4j, ADR 0071), most first as he
    /// left them; or null, its first photo's guess then being its colours. Kept apart from the guess, so a new
    /// guess (another photo dragged first) never undoes him. Empty when he said it has none of the thirteen.
    /// </summary>
    public IReadOnlyList<ColourFamily>? ChosenColours { get; private set; }

    /// <summary>
    /// What is drawn on its cloth, by which a buyer finds it in the store, or none (task 11.5d, ADR 0085). More
    /// than one where a cloth is both, flowers and paisley.
    /// </summary>
    public IReadOnlyCollection<PatternPrint> Prints => _prints.AsReadOnly();

    /// <summary>The ids of <see cref="Prints"/>, in a stable order: which was chosen first says nothing.</summary>
    public IReadOnlyList<Guid> PrintIds => _prints.Select(print => print.PrintId).Order().ToList();

    /// <summary>
    /// A new bag of the model, after the others. <paramref name="modelPatterns"/> are all the model's
    /// bags, those gone included, so a number is never given twice.
    /// </summary>
    public static ProductPattern Create(Guid id, IReadOnlyCollection<ProductPattern> modelPatterns, Guid productId, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(modelPatterns);
        if (modelPatterns.Any(pattern => pattern.ProductId != productId))
        {
            throw new ArgumentException("The bags given are not all of this model.", nameof(modelPatterns));
        }

        var number = modelPatterns.Select(pattern => pattern.Number).DefaultIfEmpty(0).Max() + 1;
        return new ProductPattern(id, productId, number, createdAt);
    }

    /// <summary>
    /// What it is made of, or nothing. The caller checks that a fabric chosen anew is on the list and
    /// switched on (ADR 0022); the one it already has may have been switched off since, and stays.
    /// </summary>
    public void SetFabric(Guid? fabricId) => FabricId = fabricId;

    public void SetSoldOut(bool isSoldOut) => IsSoldOut = isSoldOut;

    /// <summary>
    /// Its prints as the operator left them, at most <see cref="MostPrints"/>, those kept staying as they are. The
    /// caller checks that one chosen anew is on the list and switched on, as for <see cref="SetFabric"/>. Two saves
    /// in one instant may have left it more (ADR 0085); taking some off is never refused, or it would stay so.
    /// </summary>
    public Result SetPrints(IReadOnlyCollection<Guid> printIds)
    {
        ArgumentNullException.ThrowIfNull(printIds);

        var chosen = printIds.ToHashSet();
        if (chosen.Count > MostPrints && !chosen.IsSubsetOf(PrintIds))
        {
            return CatalogErrors.TooManyPrints;
        }

        _prints.RemoveAll(print => !chosen.Contains(print.PrintId));
        foreach (var printId in chosen.Where(id => _prints.TrueForAll(print => print.PrintId != id)))
        {
            _prints.Add(new PatternPrint(printId));
        }

        return Result.Success();
    }

    /// <summary>
    /// The colours the store shows it under: the operator's, or else <paramref name="guessed"/>, its first
    /// photo's guess.
    /// </summary>
    public IReadOnlyList<ColourFamily> ColoursShown(IReadOnlyList<ColourFamily> guessed) => ChosenColours ?? guessed;

    /// <summary>
    /// Its colours as the operator left them, at most <see cref="PhotoColours.MostColours"/> as the guess
    /// names, each once. The same colours as <paramref name="guessed"/>, in any order, are no correction: the
    /// guess was right, and the bag follows its first photo again.
    /// </summary>
    public Result ChooseColours(IReadOnlyList<ColourFamily> chosen, IReadOnlyList<ColourFamily> guessed)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        ArgumentNullException.ThrowIfNull(guessed);

        if (chosen.Distinct().Count() != chosen.Count)
        {
            return CatalogErrors.ColoursRepeated;
        }

        if (chosen.Count > PhotoColours.MostColours)
        {
            return CatalogErrors.TooManyColours;
        }

        ChosenColours = chosen.ToHashSet().SetEquals(guessed) ? null : [.. chosen];
        return Result.Success();
    }
}
