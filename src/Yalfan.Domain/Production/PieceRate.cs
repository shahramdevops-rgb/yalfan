using Yalfan.Domain.Common;

namespace Yalfan.Domain.Production;

/// <summary>
/// One entry of the rate card: what an outside contractor is paid for one piece of one of a
/// model's outside parts, from a start date on (ADR 0021, ADR 0033). Contractors are paid by the
/// piece; in-house workers are on a day wage, which belongs to each worker (task 5.1), not here.
/// A part done inside the workshop takes no rate.
/// <para>
/// The rate card is append-only: an entry is never changed or deleted, so every property is
/// init-only and the database refuses UPDATE and DELETE. A new rate is a new entry with its own
/// start date; a mistyped rate is corrected by a new entry with the same start date, which
/// replaces it (<see cref="RateCard"/>).
/// </para>
/// </summary>
public sealed class PieceRate : Entity
{
    private PieceRate()
    {
    }

    private PieceRate(Guid partId, Money amount, DateOnly startsOn, DateTimeOffset enteredAt)
    {
        PartId = partId;
        Amount = amount;
        StartsOn = startsOn;
        EnteredAt = enteredAt;
    }

    /// <summary>
    /// The model's outside part (ADR 0033). A part belongs to one model, so the part alone names
    /// the model too; a second column could disagree with it. One rate covers all the model's
    /// fabrics, colours and sizes (decided 1405/09/02).
    /// </summary>
    public Guid PartId { get; private init; }

    /// <summary>
    /// The pay for one piece, in Rial, more than zero: the model's rate for the part. A work order
    /// may carry another one for its contractor, for that work order only (task 2.2).
    /// </summary>
    public Money Amount { get; private init; } = null!;

    /// <summary>
    /// The workshop's day from which the rate is paid. It may be in the past (a rate taken over
    /// from the paper book) or in the future (a raise announced for next month).
    /// </summary>
    public DateOnly StartsOn { get; private init; }

    /// <summary>When the entry was typed. Among entries with the same start date, the later one wins.</summary>
    public DateTimeOffset EnteredAt { get; private init; }

    /// <summary>
    /// A new rate for <paramref name="part"/>. Refused for a part done inside the workshop, which
    /// gets no work order, and for a switched-off part, which is given no new work (ADR 0022). The
    /// caller checks that the part's model is active, because the model is the catalog's row.
    /// </summary>
    public static Result<PieceRate> Create(
        ProductPart part,
        Money amount,
        DateOnly startsOn,
        DateTimeOffset enteredAt)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(amount);

        // The use case builds the amount from Rial; another currency is a bug, not a user mistake.
        if (amount.Currency != Currency.Irr)
        {
            throw new ArgumentException("A piece rate is paid in Rial (ADR 0002).", nameof(amount));
        }

        if (part.Place != PartPlace.Outside)
        {
            return ProductionErrors.PartInside;
        }

        if (!part.IsActive)
        {
            return ProductionErrors.PartInactive;
        }

        if (!amount.IsPositive)
        {
            return ProductionErrors.RateNotPositive;
        }

        return new PieceRate(part.Id, amount, startsOn, enteredAt);
    }
}
