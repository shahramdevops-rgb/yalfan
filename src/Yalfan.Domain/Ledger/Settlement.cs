using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

/// <summary>
/// A settlement (تسویه, task 2.7, ADR 0040): a set of one contractor's work orders, finished and
/// checked, closed at one moment under a number people read («تسویه‌ی ۳»). From then on those work
/// orders take no change at all; a mistake found later is fixed by an entry in the account with
/// its reason.
/// <para>
/// It writes nothing to the account: each check posted its own pay the moment it was saved (task
/// 2.5), so posting the work again would count it twice. What it says in money is added up from
/// the account's entries, never stored: the work of its work orders (their pay lines), and the
/// balance at its moment (every entry recorded up to it). Its work orders cannot change, so the
/// first never moves; the entries are append-only, so the second does not either.
/// </para>
/// <para>
/// The work orders name their settlement (<c>WorkOrder.SettlementId</c>), each set once through
/// <c>WorkOrder.Settle</c>, which keeps the rules of what may be settled. A settlement is never
/// changed, deleted or taken back (decided on the plan of 2.7), and the database refuses all three.
/// </para>
/// </summary>
public sealed class Settlement : Entity
{
    /// <summary>The first settlement number: written after the word «تسویه‌ی», as a work order's after «برگهٔ کار».</summary>
    public const int FirstNumber = 1;

    /// <summary>
    /// The most work orders in one settlement: far more than a contractor brings back between two
    /// settlements (a few dozen a month), so it only stops a runaway request.
    /// </summary>
    public const int MaxWorkOrders = 200;

    private Settlement()
    {
    }

    private Settlement(int number, Guid contractorId, DateTimeOffset recordedAt)
    {
        Number = number;
        ContractorId = contractorId;
        RecordedAt = recordedAt;
    }

    /// <summary>The number people read (1, 2, …), from a database sequence; unique, never changes.</summary>
    public int Number { get; private init; }

    /// <summary>Whose work orders it closes: one contractor's, every one of them his.</summary>
    public Guid ContractorId { get; private init; }

    /// <summary>When it was saved; the balance it shows is that of every entry recorded up to it.</summary>
    public DateTimeOffset RecordedAt { get; private init; }

    /// <summary>
    /// A settlement numbered <paramref name="number"/> for <paramref name="contractorId"/>, at
    /// <paramref name="recordedAt"/>, the moment it is saved. Its work orders are settled by the
    /// use case, each through its own rules, in the same save.
    /// </summary>
    public static Settlement Create(int number, Guid contractorId, DateTimeOffset recordedAt)
    {
        // The number comes from the sequence and the contractor from the route: either wrong is a bug.
        if (number < FirstNumber)
        {
            throw new ArgumentOutOfRangeException(nameof(number), number, $"A settlement number starts at {FirstNumber}.");
        }

        if (contractorId == Guid.Empty)
        {
            throw new ArgumentException("A settlement names its contractor.", nameof(contractorId));
        }

        return new Settlement(number, contractorId, recordedAt);
    }
}
