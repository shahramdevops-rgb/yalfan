using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

/// <summary>
/// One part of a model's making (قسمت), such as its body, its handle or its packing (ADR 0033).
/// Each model has its own parts; their names are not shared between models. A part is done
/// outside, by a contractor paid by the piece, or inside the workshop, with no rate and no work
/// order; the side never changes once the part is added.
/// <para>
/// The rules that need the model's other parts (a name used once among its active parts, the
/// number of parts, the order) take them as an argument: a model has a few parts, and they belong
/// to the Production module, not to the catalog's model.
/// </para>
/// </summary>
public sealed class ProductPart : Entity
{
    public const int NameMaxLength = 50;

    /// <summary>More than any bag has, switched-off parts included; stops a runaway request, not the workshop.</summary>
    public const int MaxPerProduct = 30;

    /// <summary>
    /// The parts every new model starts with, all inside, in the order of the work: almost every
    /// bag is ironed, gets its hardware fitted and is packed in the workshop (decided 1405/09/08).
    /// A model without one of them switches it off.
    /// </summary>
    public static readonly IReadOnlyList<string> WorkshopPartNames = ["اتوکاری", "یراق‌آلات و نصب", "بسته‌بندی"];

    private ProductPart()
    {
    }

    private ProductPart(Guid productId, string name, PartPlace place, Guid? stageId, int position)
    {
        ProductId = productId;
        Name = name;
        Place = place;
        StageId = stageId;
        Position = position;
        IsActive = true;
    }

    /// <summary>The model; never changes.</summary>
    public Guid ProductId { get; private init; }

    /// <summary>
    /// A single Persian column, not translation rows: parts are shown only in the Persian panels,
    /// never in the store (ADR 0006 covers catalog text only).
    /// </summary>
    public string Name { get; private set; } = null!;

    /// <summary>Outside or inside, chosen when the part is added; never changes (decided 1405/09/08).</summary>
    public PartPlace Place { get; private init; }

    /// <summary>
    /// The kind of work an outside part is, one of the shared stages (usually «دوخت»), so a work
    /// order offers only the contractors who do it (2.2). Always set on an outside part; never
    /// on an inside one, which gets no contractor.
    /// </summary>
    public Guid? StageId { get; private set; }

    /// <summary>
    /// The part's place among the model's parts of its own side, from 1, dragged by the operator.
    /// For reading only: no part must be done before another (ADR 0033). Not unique, for the
    /// stages' reason (ADR 0022): a swap would fail half way.
    /// </summary>
    public int Position { get; private set; }

    /// <summary>
    /// A switched-off part is left out of new work and its name may be used again; what already
    /// points at it keeps it. There is no delete: rates and work orders will point at parts.
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// A new part of a model, at the end of its side. <paramref name="modelParts"/> are every part
    /// the model already has, switched-off ones included. An outside part names its kind of work
    /// (<paramref name="stageId"/>); an inside part names none. The caller checks that the model
    /// is active and that the stage exists and is active, because those are other rows.
    /// </summary>
    public static Result<ProductPart> Add(
        IReadOnlyCollection<ProductPart> modelParts,
        Guid productId,
        string? name,
        PartPlace place,
        Guid? stageId)
    {
        ArgumentNullException.ThrowIfNull(modelParts);
        OfOneModel(modelParts, productId);

        if (!Enum.IsDefined(place))
        {
            throw new ArgumentOutOfRangeException(nameof(place), place, "A part is done outside or inside.");
        }

        var checkedName = CheckName(name);
        if (checkedName.IsFailure)
        {
            return checkedName.Error;
        }

        var kind = CheckStage(place, stageId);
        if (kind.IsFailure)
        {
            return kind.Error;
        }

        if (modelParts.Count >= MaxPerProduct)
        {
            return ProductionErrors.TooManyParts;
        }

        if (NameTaken(modelParts, checkedName.Value, exceptId: null))
        {
            return ProductionErrors.PartNameTaken;
        }

        var position = modelParts.Where(part => part.Place == place).Select(part => part.Position).DefaultIfEmpty(0).Max() + 1;
        return new ProductPart(productId, checkedName.Value, place, stageId, position);
    }

    /// <summary>The parts a new model starts with: <see cref="WorkshopPartNames"/>, inside, in that order.</summary>
    public static IReadOnlyList<ProductPart> WorkshopParts(Guid productId)
    {
        if (productId == Guid.Empty)
        {
            throw new ArgumentException("A part belongs to a model.", nameof(productId));
        }

        return WorkshopPartNames
            .Select((name, index) => new ProductPart(productId, name, PartPlace.Inside, stageId: null, index + 1))
            .ToList();
    }

    /// <summary>
    /// The parts in the order the panel shows them: outside parts first, then inside ones, each
    /// side in the order the operator dragged it. The id breaks a tie, which only two parts added
    /// at the same moment can make.
    /// </summary>
    public static IOrderedEnumerable<ProductPart> InOrder(IEnumerable<ProductPart> parts) =>
        parts.OrderBy(part => part.Place).ThenBy(part => part.Position).ThenBy(part => part.Id);

    /// <summary>
    /// Corrects the name. An active part's name must not be another active part's of the model;
    /// a switched-off part is checked when it is switched on again.
    /// </summary>
    public Result Rename(IReadOnlyCollection<ProductPart> modelParts, string? name)
    {
        ArgumentNullException.ThrowIfNull(modelParts);
        OfOneModel(modelParts, ProductId);

        var checkedName = CheckName(name);
        if (checkedName.IsFailure)
        {
            return checkedName.Error;
        }

        if (IsActive && NameTaken(modelParts, checkedName.Value, exceptId: Id))
        {
            return ProductionErrors.PartNameTaken;
        }

        Name = checkedName.Value;
        return Result.Success();
    }

    /// <summary>
    /// Gives an outside part another kind of work, when it was chosen wrongly or the work changed.
    /// An inside part has none. The caller checks that a newly chosen stage exists and is active.
    /// </summary>
    public Result ChangeStage(Guid stageId)
    {
        if (stageId == Guid.Empty)
        {
            throw new ArgumentException("A kind of work is a stage.", nameof(stageId));
        }

        if (Place == PartPlace.Inside)
        {
            return ProductionErrors.PartInside;
        }

        StageId = stageId;
        return Result.Success();
    }

    /// <summary>
    /// Switches the part on again, in the place it had. Refused when an active part of the model
    /// has taken its name meanwhile, because two active parts with one name cannot be told apart
    /// on a work order.
    /// </summary>
    public Result Activate(IReadOnlyCollection<ProductPart> modelParts)
    {
        ArgumentNullException.ThrowIfNull(modelParts);
        OfOneModel(modelParts, ProductId);

        if (!IsActive && NameTaken(modelParts, Name, exceptId: Id))
        {
            return ProductionErrors.PartNameTaken;
        }

        IsActive = true;
        return Result.Success();
    }

    public void Deactivate() => IsActive = false;

    /// <summary>
    /// Puts the model's parts in the order of <paramref name="orderedIds"/>, the whole list as the
    /// operator left it after dragging, as for the stages (ADR 0022). Each part takes its place
    /// among the parts of its own side. A list that does not name every part exactly once was
    /// made from an old copy (another user added a part meanwhile), and changes nothing.
    /// </summary>
    public static Result Reorder(IReadOnlyCollection<ProductPart> modelParts, IReadOnlyList<Guid> orderedIds)
    {
        ArgumentNullException.ThrowIfNull(modelParts);
        ArgumentNullException.ThrowIfNull(orderedIds);

        var byId = modelParts.ToDictionary(part => part.Id);
        if (orderedIds.Count != byId.Count
            || orderedIds.Distinct().Count() != orderedIds.Count
            || !orderedIds.All(byId.ContainsKey))
        {
            return ProductionErrors.PartOrderOutdated;
        }

        foreach (var side in orderedIds.Select(id => byId[id]).GroupBy(part => part.Place))
        {
            var position = 1;
            foreach (var part in side)
            {
                part.Position = position++;
            }
        }

        return Result.Success();
    }

    private static bool NameTaken(IEnumerable<ProductPart> modelParts, string name, Guid? exceptId) =>
        modelParts.Any(part => part.IsActive && part.Id != exceptId && part.Name == name);

    private static Result CheckStage(PartPlace place, Guid? stageId) => place switch
    {
        PartPlace.Outside when stageId is null || stageId == Guid.Empty => ProductionErrors.PartStageRequired,
        PartPlace.Inside when stageId is not null => ProductionErrors.PartStageNotAllowed,
        _ => Result.Success(),
    };

    /// <summary>The normalized name, or why it cannot be used.</summary>
    private static Result<string> CheckName(string? value)
    {
        var name = PersianText.Normalize(value);

        if (name.Length == 0)
        {
            return ProductionErrors.NameRequired;
        }

        if (name.Length > NameMaxLength)
        {
            return ProductionErrors.NameTooLong;
        }

        return name;
    }

    /// <summary>The other parts given to a rule are the same model's; anything else is a bug in the caller.</summary>
    private static void OfOneModel(IEnumerable<ProductPart> modelParts, Guid productId)
    {
        if (productId == Guid.Empty || modelParts.Any(part => part.ProductId != productId))
        {
            throw new ArgumentException("The parts given are not all of this model.", nameof(modelParts));
        }
    }
}
