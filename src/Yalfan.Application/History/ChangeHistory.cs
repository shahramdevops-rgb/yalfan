namespace Yalfan.Application.History;

/// <summary>
/// One page of a record's change history, newest save first (ADR 0027). <see cref="Before"/> is
/// what to send for the next, older page; null when there is none.
/// </summary>
public sealed record HistoryPage(IReadOnlyList<HistorySave> Saves, DateTimeOffset? Before);

/// <summary>
/// One save: everything one person stored at one moment. <see cref="By"/> is the user's name;
/// null when the system made it (start-up, a job).
/// </summary>
public sealed record HistorySave(DateTimeOffset At, string? By, IReadOnlyList<HistoryChange> Changes);

/// <summary>
/// What one save did to one part of the record: the model or person itself, a size, a bag, a
/// rate, a part of the model's making or a stage. <see cref="Label"/> names the part (the size, the bag's number, the rate's part, the stage) with
/// today's name; null for the record itself.
/// </summary>
public sealed record HistoryChange(HistoryPart Part, HistoryAction Action, string? Label, IReadOnlyList<HistoryField> Fields);

/// <summary>
/// One field before and after, as text: ids already replaced by names, a yes or no as
/// <c>true</c>/<c>false</c>, a day as <c>2026-11-20</c>, an amount as its Rial digits. A created
/// part has only <see cref="New"/>. An IBAN says only whether there was one, never the number,
/// and nothing at all in entries written before that was recorded (ADR 0027).
/// </summary>
public sealed record HistoryField(HistoryFieldName Name, string? Old, string? New);

public enum HistoryPart
{
    Model,
    Size,

    /// <summary>One of the model's bags in the store (task 11.4i), named by its number in the model.</summary>
    Pattern,

    /// <summary>A photo (ADR 0067), named by the number of the bag in the store it is of.</summary>
    Photo,
    Rate,

    /// <summary>A part of the model's making (ADR 0033), named after its part, like a size.</summary>
    Part,
    Contractor,
    Worker,
    Stage,
}

public enum HistoryAction
{
    Created,
    Updated,
    Deleted,
}

public enum HistoryFieldName
{
    Name,
    Description,
    Category,
    Active,
    Position,
    Fabric,
    Amount,
    StartsOn,
    FullName,
    MobileNumber,
    Notes,
    StartDate,
    Iban,

    /// <summary>Outside or inside, as stored: <c>Outside</c>, <c>Inside</c>. Recorded once, when the part is added.</summary>
    Place,

    /// <summary>The kind of work of an outside part: a stage, by its name.</summary>
    Stage,

    /// <summary>Whether the store shows the model (ADR 0060): <c>true</c> or <c>false</c>. Off for every new model.</summary>
    InStore,

    /// <summary>When a photo was taken off its model (ADR 0067); it never comes back.</summary>
    Removed,

    /// <summary>
    /// A bag's colours in the store as the operator put them right (ADR 0071): their codes joined by commas,
    /// <c>Navy,Pink</c>, an empty text for none, and nothing for the guess of its first photo.
    /// </summary>
    Colours,

    /// <summary>What the store sells the model for, in Rial, or nothing (ADR 0079).</summary>
    Price,

    /// <summary>A measure of a bag, in centimetres, or nothing (ADR 0081): of the model's, or of one of its sizes.</summary>
    Width,
    Height,
    Depth,
    Strap,

    /// <summary>
    /// A text on the store's Arabic or English pages, a model's or one of its sizes', or nothing while they show
    /// the Persian (ADR 0084). Named by the language, so a line says which.
    /// </summary>
    ArabicName,
    ArabicDescription,
    EnglishName,
    EnglishDescription,

    /// <summary>
    /// A print of a bag in the store, by its name (ADR 0085): given to it, only <c>New</c>, or taken off it, only
    /// <c>Old</c>. A save that did both, or several, has a line for each.
    /// </summary>
    Print,

    /// <summary>Whether a bag in the store is sold out (ADR 0098): <c>true</c> or <c>false</c>. No new bag is.</summary>
    SoldOut,
}
