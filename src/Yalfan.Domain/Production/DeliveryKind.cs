namespace Yalfan.Domain.Production;

/// <summary>
/// What one row of a work order's deliveries records (ADR 0035, ADR 0036). Read from the row's
/// columns, never stored on its own, so it cannot disagree with them.
/// </summary>
public enum DeliveryKind
{
    /// <summary>Pieces brought back and checked the moment they arrive: good, rework, rejected.</summary>
    Check = 1,

    /// <summary>A wrongly typed check taken back, with its reason and that check's counts.</summary>
    Reversal = 2,

    /// <summary>
    /// Pieces still with the contractor taken back, unpaid, and given to another one on a new work
    /// order, which the row names («انتقال به دیگری»).
    /// </summary>
    Move = 3,

    /// <summary>
    /// A mistaken work order cancelled («باطل») while none of its pieces had come back: every piece
    /// still with him taken back, with the reason. The work order takes nothing after it.
    /// </summary>
    Cancellation = 4,
}
