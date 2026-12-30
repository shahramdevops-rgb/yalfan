using Yalfan.Domain.Common;

namespace Yalfan.Domain.Sales;

/// <summary>
/// What sending a parcel by post costs a buyer of the store, and from what purchase on it is free (task 12.2, ADR 0100).
/// One row for the whole store: one amount for every parcel, since the post charges by weight and road and not by the price
/// of what is in it (ADR 0095). Written in the panel; the store's own sentence of it and each order read it here, so the
/// two never say different things. An order copies it, so a new one changes no order there is.
/// </summary>
public sealed class PostCharge
{
    /// <summary>The one row there is.</summary>
    public const int OnlyId = 1;

    /// <summary>As large as an amount typed in the panel gets (ADR 0024).</summary>
    public const long MaxAmount = 999_999_999_999_999;

    private PostCharge()
    {
    }

    public int Id { get; private init; } = OnlyId;

    /// <summary>In Rial, paid with the bags.</summary>
    public Money Price { get; private set; } = null!;

    /// <summary>From bags of this much together the post is free; null when it never is.</summary>
    public Money? FreeFrom { get; private set; }

    /// <summary>Raised by every change, which names the one its page was showing: a save from a stale page is refused (Q.13).</summary>
    public int Revision { get; private set; } = 1;

    public static Result<PostCharge> Set(Money price, Money? freeFrom)
    {
        var charge = new PostCharge();
        var put = charge.Put(price, freeFrom);
        return put.IsFailure ? put.Error : charge;
    }

    /// <summary>As the page left it. <paramref name="revision"/> is the one it was showing.</summary>
    public Result Change(int revision, Money price, Money? freeFrom)
    {
        if (revision != Revision)
        {
            return SalesErrors.PostChargeChanged;
        }

        if (price == Price && freeFrom == FreeFrom)
        {
            return Result.Success();
        }

        var put = Put(price, freeFrom);
        if (put.IsSuccess)
        {
            Revision++;
        }

        return put;
    }

    /// <summary>What the post costs for bags of this much together: nothing from <see cref="FreeFrom"/> on.</summary>
    public Money For(Money bags)
    {
        ArgumentNullException.ThrowIfNull(bags);
        return FreeFrom is not null && bags >= FreeFrom ? Money.Zero(Price.Currency) : Price;
    }

    private Result Put(Money price, Money? freeFrom)
    {
        ArgumentNullException.ThrowIfNull(price);
        foreach (var amount in new[] { price, freeFrom }.OfType<Money>())
        {
            // The use case builds the amounts from Rial; another currency is a bug, not a user's mistake.
            if (amount.Currency != Currency.Irr)
            {
                throw new ArgumentException("What the post costs is in Rial (ADR 0002).", nameof(price));
            }

            if (!amount.IsPositive)
            {
                return SalesErrors.PostChargeNotPositive;
            }

            if (amount.Amount > MaxAmount)
            {
                return SalesErrors.PostChargeTooLarge;
            }
        }

        Price = price;
        FreeFrom = freeFrom;
        return Result.Success();
    }
}
