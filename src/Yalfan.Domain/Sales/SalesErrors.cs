using Yalfan.Domain.Common;

namespace Yalfan.Domain.Sales;

public static class SalesErrors
{
    /// <summary>The page showed other prices than today's, or another cost of the post: the buyer sees them first.</summary>
    public static readonly Error PricesChanged = Error.Conflict("sales.prices_changed");

    /// <summary>One of the bags cannot be bought now: sold out, with no price, or no longer in the store in that size.</summary>
    public static readonly Error BagNotSold = Error.Conflict("sales.bag_not_sold");

    /// <summary>One number has left as many orders as it may in a day.</summary>
    public static readonly Error TooManyOrders = Error.Rule("sales.too_many_orders");

    /// <summary>No such order, or not one of his: the answer is the same, so a number tells nothing of another's.</summary>
    public static readonly Error OrderNotFound = Error.NotFound("sales.order_not_found");

    /// <summary>A name, the city, the address or the house number is missing.</summary>
    public static readonly Error DetailsMissing = Error.Validation("sales.details_missing");

    public static readonly Error DetailsTooLong = Error.Validation("sales.details_too_long");

    /// <summary>Not the ten digits of an Iranian postal code.</summary>
    public static readonly Error PostalCodeInvalid = Error.Validation("sales.postal_code_invalid");

    /// <summary>With the other two the receiver pays for the sending, which nobody asks of a gift's.</summary>
    public static readonly Error GiftByPostOnly = Error.Validation("sales.gift_by_post_only");

    public static readonly Error PostChargeNotPositive = Error.Validation("sales.post_charge_not_positive");

    public static readonly Error PostChargeTooLarge = Error.Validation("sales.post_charge_too_large");

    /// <summary>Another has changed what the post costs since the page was opened (Q.13).</summary>
    public static readonly Error PostChargeChanged = Error.Conflict("sales.post_charge_changed");
}
