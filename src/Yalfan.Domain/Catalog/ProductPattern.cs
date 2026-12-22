using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

/// <summary>
/// One bag of a model as the store sells it: what its photos show (task 11.4i). Colour does not matter in
/// production, and a buyer buys the bag in the photo, so the store's bags come from the photos the workshop
/// puts in, not from production's bags of a fabric × colour × size (<see cref="Variant"/>), which work orders
/// point at and this never touches. Each is sold in every size of its model.
/// <para>
/// Made by its first photo, so it never exists with none put in; gone from the panel and the store when
/// every photo is taken off, its row kept for the history and its number never given again, since a buyer
/// may have been told it. Its colours are its first photo's guess (<see cref="ProductPhoto.Colours"/>).
/// </para>
/// </summary>
public sealed class ProductPattern : Entity
{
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

    public DateTimeOffset CreatedAt { get; private init; }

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
}
