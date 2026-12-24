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

    public static readonly Error OrderNotFound = Error.NotFound("production.order_not_found");

    /// <summary>
    /// The order was changed by someone else after the page that sent this save was loaded (Q.13,
    /// ADR 0034). Nothing is saved; the panel says so and opens the order again.
    /// </summary>
    public static readonly Error OrderChanged = Error.Conflict("production.order_changed");

    /// <summary>A closed order is not changed; it is reopened first.</summary>
    public static readonly Error OrderClosed = Error.Rule("production.order_closed");

    /// <summary>An order asks for at least one piece: it has at least one line.</summary>
    public static readonly Error OrderPiecesRequired = Error.Validation("production.order_pieces_required");

    /// <summary>A line's number of pieces is a whole number from 1 to <c>ProductionOrder.MaxQuantity</c>.</summary>
    public static readonly Error OrderQuantityInvalid = Error.Validation("production.order_quantity_invalid");

    /// <summary>The same size twice in one order, or two lines with none; its numbers belong on one line.</summary>
    public static readonly Error OrderSizeDuplicate = Error.Validation("production.order_size_duplicate");

    /// <summary>
    /// A work order's return day before the workshop's today. The panel types it as days from today, so
    /// one in the past is a mistake, not a choice (ADR 0003).
    /// </summary>
    public static readonly Error DueDatePast = Error.Validation("production.due_date_past");

    /// <summary>The size is not one of the order's model's; a model with no sizes has none to name.</summary>
    public static readonly Error SizeNotFound = Error.NotFound("production.size_not_found");

    /// <summary>
    /// The model has sizes, and pieces newly put on the order do not say which (ADR 0080). A line made
    /// before the model had any stays as it is.
    /// </summary>
    public static readonly Error SizeRequired = Error.Validation("production.size_required");

    /// <summary>
    /// The pieces of an order that work orders were issued from no longer change: the pieces given out
    /// were counted against them (ADR 0034, ADR 0003).
    /// </summary>
    public static readonly Error OrderStarted = Error.Rule("production.order_started");

    public static readonly Error WorkOrderNotFound = Error.NotFound("production.work_order_not_found");

    /// <summary>The contractor a work order names does not exist (Parties answers in its own codes).</summary>
    public static readonly Error ContractorNotFound = Error.NotFound("production.contractor_not_found");

    /// <summary>A switched-off contractor is given no new work; his old work orders stay (ADR 0022).</summary>
    public static readonly Error ContractorInactive = Error.Rule("production.contractor_inactive");

    /// <summary>
    /// The contractor has not ticked the part's kind of work on his profile (decided on the plan
    /// of 2.2): the stages there say what he does, and the fix is one tick on his profile.
    /// </summary>
    public static readonly Error ContractorStageMissing = Error.Rule("production.contractor_stage_missing");

    /// <summary>
    /// The outside part has no rate in force today, so no work order is issued for it (decided
    /// 1405/09/08): the rate is copied on the day of issue. The rate is written on the model's page.
    /// </summary>
    public static readonly Error PartRateMissing = Error.Rule("production.part_rate_missing");

    /// <summary>
    /// The model's rate for the part was changed after the issuing page showed it (Q.13): nothing
    /// is issued, and the page shows the rate again, so a rate is never paid unseen (ADR 0003).
    /// </summary>
    public static readonly Error RateChanged = Error.Conflict("production.rate_changed");

    /// <summary>A work order gives out at least one piece.</summary>
    public static readonly Error WorkQuantityInvalid = Error.Validation("production.work_quantity_invalid");

    /// <summary>More pieces than are left of the part on the order: the order's pieces less those already given out.</summary>
    public static readonly Error QuantityOverRemaining = Error.Rule("production.quantity_over_remaining");

    /// <summary>
    /// The work order was changed by someone else after the page that sent this save was loaded
    /// (Q.13): a delivery or a correction was saved meanwhile. Nothing is saved; the page loads
    /// the work order again (ADR 0035).
    /// </summary>
    public static readonly Error WorkOrderChanged = Error.Conflict("production.work_order_changed");

    /// <summary>A delivery counts at least one piece, good, rework or rejected.</summary>
    public static readonly Error DeliveryEmpty = Error.Validation("production.delivery_empty");

    /// <summary>
    /// More pieces counted than are still with the contractor: those given out less those already
    /// back good or rejected (ADR 0035). Totals never exceed what was issued.
    /// </summary>
    public static readonly Error DeliveryOverOutstanding = Error.Rule("production.delivery_over_outstanding");

    /// <summary>The delivery to correct is not one of this work order's.</summary>
    public static readonly Error DeliveryNotFound = Error.NotFound("production.delivery_not_found");

    /// <summary>
    /// The delivery was already taken back, or is itself a reversal: a check is taken back once,
    /// and a reversal is never taken back, the check is entered again (ADR 0035).
    /// </summary>
    public static readonly Error DeliveryReversed = Error.Rule("production.delivery_reversed");

    /// <summary>
    /// A correction or a cancellation says why (decided on the plans of 2.3 and 2.3b): one with no
    /// reason means nothing later.
    /// </summary>
    public static readonly Error ReasonRequired = Error.Validation("production.reason_required");

    /// <summary>A reason is at most <c>WorkOrderDelivery.ReasonMaxLength</c> characters.</summary>
    public static readonly Error ReasonTooLong = Error.Validation("production.reason_too_long");

    /// <summary>
    /// The work order is cancelled (ADR 0036): every piece still with him was taken back, so it
    /// takes no delivery, correction, move or second cancellation. It stays visible as it is.
    /// </summary>
    public static readonly Error WorkOrderCancelled = Error.Rule("production.work_order_cancelled");

    /// <summary>
    /// A work order with a check that stands is not cancelled: some of its pieces came back and he
    /// is owed for them (ADR 0003 question 2). The pieces still with him are moved instead, or a
    /// wrong check is corrected first.
    /// </summary>
    public static readonly Error WorkOrderDelivered = Error.Rule("production.work_order_delivered");

    /// <summary>No piece is still with him to cancel: every one was moved to other work orders already.</summary>
    public static readonly Error NothingOutstanding = Error.Rule("production.nothing_outstanding");

    /// <summary>More pieces to move than are still with the contractor, rework included (ADR 0036).</summary>
    public static readonly Error TakeBackOverOutstanding = Error.Rule("production.take_back_over_outstanding");

    /// <summary>
    /// Work is moved to another contractor, not to the one who has it: that would change the rate
    /// of pieces he already holds, while a wrong rate is fixed by cancelling the work order (ADR 0036).
    /// </summary>
    public static readonly Error MoveSameContractor = Error.Rule("production.move_same_contractor");

    /// <summary>
    /// The work order is settled (ADR 0040): it takes no delivery, correction, move, cancellation
    /// or second settlement. A mistake found after the settlement is fixed by an entry in the
    /// account with its reason: a deduction when he got too much, the credit of task 2.7b when he
    /// got too little.
    /// </summary>
    public static readonly Error WorkOrderSettled = Error.Rule("production.work_order_settled");

    /// <summary>
    /// Pieces of the work order are still with him, rework included, so it is not settled yet
    /// (ADR 0040): a settled work order cannot change, and a fixed piece is paid on it when it
    /// comes back good.
    /// </summary>
    public static readonly Error WorkOrderOutstanding = Error.Rule("production.work_order_outstanding");

    /// <summary>
    /// No piece of the work order came back: every one was moved to other work orders before any
    /// check, so it holds nothing to settle, as a cancelled one (ADR 0040).
    /// </summary>
    public static readonly Error NothingCameBack = Error.Rule("production.nothing_came_back");
}
