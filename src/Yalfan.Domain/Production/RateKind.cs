using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

/// <summary>
/// Which rate a work order is issued at, as the manager answered when the contractor was chosen
/// (decided 1405/09/08): the model's rate for the part, or another one for this work order only,
/// because contractors are not all paid the same (ADR 0003).
/// </summary>
public enum RateKind
{
    /// <summary>The model's rate for the part in force on the day of issue («همین نرخ»).</summary>
    Model = 1,

    /// <summary>Another rate, for this work order only («نرخ دیگر برای این برگهٔ کار»).</summary>
    Other = 2,
}

/// <summary>
/// The rate the issuing page sent: its kind and the amount per piece, in Rial. For
/// <see cref="RateKind.Model"/> the amount is the model's rate the page was showing, so a rate
/// changed since is refused rather than paid unseen (ADR 0003).
/// </summary>
public sealed record AgreedRate(RateKind Kind, Money Amount);
