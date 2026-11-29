using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

public static class ProductionErrors
{
    public static readonly Error NameRequired = Error.Validation("production.name_required");

    public static readonly Error NameTooLong = Error.Validation("production.name_too_long");

    /// <summary>Another stage already has this Persian name.</summary>
    public static readonly Error NameTaken = Error.Conflict("production.name_taken");

    public static readonly Error StageNotFound = Error.NotFound("production.stage_not_found");

    /// <summary>A deactivated stage newly chosen as an outside part's kind of work (ADR 0022).</summary>
    public static readonly Error StageInactive = Error.Rule("production.stage_inactive");

    /// <summary>
    /// The new order does not name every stage exactly once: it was made from an old copy of the
    /// list, for example while another user added a stage. The panel reloads the list.
    /// </summary>
    public static readonly Error StageOrderOutdated = Error.Conflict("production.stage_order_outdated");

    /// <summary>The model a rate names does not exist (the catalog's own code is the catalog's).</summary>
    public static readonly Error ProductNotFound = Error.NotFound("production.product_not_found");

    /// <summary>A new rate for a deactivated model; its old rates stay (task 1.6.2, ADR 0023).</summary>
    public static readonly Error ProductInactive = Error.Rule("production.product_inactive");

    /// <summary>A piece rate is more than zero; a part that is not paid is done inside and has no rate at all.</summary>
    public static readonly Error RateNotPositive = Error.Validation("production.rate_not_positive");

    /// <summary>The part is not one of this model's parts (ADR 0033).</summary>
    public static readonly Error PartNotFound = Error.NotFound("production.part_not_found");

    /// <summary>
    /// Another active part of the same model already has this name; two models may share one
    /// (a handle in many). A switched-off part's name may be used again.
    /// </summary>
    public static readonly Error PartNameTaken = Error.Conflict("production.part_name_taken");

    /// <summary>An outside part names its kind of work (a stage), so a work order can offer the contractors who do it.</summary>
    public static readonly Error PartStageRequired = Error.Validation("production.part_stage_required");

    /// <summary>An inside part names no kind of work: it gets no contractor.</summary>
    public static readonly Error PartStageNotAllowed = Error.Validation("production.part_stage_not_allowed");

    /// <summary>
    /// The part is done inside the workshop, so it takes no kind of work, no rate (2.0c) and later
    /// no work order (2.2): what was asked is for outside parts only. A part never moves between
    /// outside and inside.
    /// </summary>
    public static readonly Error PartInside = Error.Rule("production.part_inside");

    /// <summary>A new rate for a switched-off part, which is given no new work; its old rates stay (ADR 0022).</summary>
    public static readonly Error PartInactive = Error.Rule("production.part_inactive");

    /// <summary>The model has <c>ProductPart.MaxPerProduct</c> parts already, switched-off ones included.</summary>
    public static readonly Error TooManyParts = Error.Rule("production.too_many_parts");

    /// <summary>
    /// The new order does not name every part of the model exactly once: it was made from an old
    /// copy, for example while another user added a part. The panel reloads the parts.
    /// </summary>
    public static readonly Error PartOrderOutdated = Error.Conflict("production.part_order_outdated");
}
