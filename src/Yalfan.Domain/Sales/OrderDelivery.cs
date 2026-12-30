using Yalfan.Domain.Common;

namespace Yalfan.Domain.Sales;

/// <summary>By what a buyer's bags are sent (the developer, 1405/10/08; ADR 0095).</summary>
public enum DeliveryMethod
{
    /// <summary>The post: paid with the bags (<see cref="PostCharge"/>), since it takes no parcel paid for on receipt.</summary>
    Post,

    /// <summary>Tipax: paid by whoever takes the parcel.</summary>
    Tipax,

    /// <summary>The freight company Vatan: paid by whoever takes the parcel.</summary>
    Vatan,
}

/// <summary>
/// Where an order's bags go and to whom, as the buyer typed it (task 12.2, ADR 0100): his name, the receiver's name and
/// mobile when it is for someone else, the address in the parts the workshop writes on a parcel, and whether it is a gift. The
/// buyer's own number is not here: it is the one he logged in with.
/// </summary>
public sealed record OrderDelivery
{
    public const int NameMaxLength = 100;
    public const int CityMaxLength = 50;
    public const int AddressMaxLength = 300;
    public const int HouseNumberMaxLength = 20;
    public const int UnitMaxLength = 20;
    public const int GiftMessageMaxLength = 300;
    public const int PostalCodeLength = 10;

    private OrderDelivery()
    {
    }

    public string BuyerName { get; private init; } = null!;

    /// <summary>Null when the buyer takes it himself; then <see cref="ReceiverMobile"/> is null too.</summary>
    public string? ReceiverName { get; private init; }

    public MobileNumber? ReceiverMobile { get; private init; }

    public string City { get; private init; } = null!;

    public string Address { get; private init; } = null!;

    /// <summary>«پلاک», words as well as a number: «۱۲/۱», «ندارد».</summary>
    public string HouseNumber { get; private init; } = null!;

    public string? Unit { get; private init; }

    /// <summary>Ten Latin digits.</summary>
    public string? PostalCode { get; private init; }

    public DeliveryMethod Method { get; private init; }

    /// <summary>Wrapped, with a card, and no price in the parcel.</summary>
    public bool IsGift { get; private init; }

    /// <summary>The card's words, in the lines he typed; null for a gift with none.</summary>
    public string? GiftMessage { get; private init; }

    public static Result<OrderDelivery> Create(
        string? buyerName,
        (string? Name, string? Mobile)? receiver,
        string? city,
        string? address,
        string? houseNumber,
        string? unit,
        string? postalCode,
        DeliveryMethod method,
        (bool IsGift, string? Message) gift)
    {
        MobileNumber? receiverMobile = null;
        if (receiver is { } other)
        {
            var mobile = MobileNumber.Create(other.Mobile);
            if (mobile.IsFailure)
            {
                return mobile.Error;
            }

            receiverMobile = mobile.Value;
        }

        var code = PostalCodeIn(postalCode);
        if (code.IsFailure)
        {
            return code.Error;
        }

        if (gift.IsGift && method != DeliveryMethod.Post)
        {
            return SalesErrors.GiftByPostOnly;
        }

        var delivery = new OrderDelivery
        {
            BuyerName = PersianText.Normalize(buyerName),
            ReceiverName = receiver is null ? null : PersianText.Normalize(receiver.Value.Name),
            ReceiverMobile = receiverMobile,
            City = PersianText.Normalize(city),
            Address = PersianText.Normalize(address),
            HouseNumber = PersianText.Normalize(houseNumber),
            Unit = PersianText.Normalize(unit) is { Length: > 0 } typedUnit ? typedUnit : null,
            PostalCode = code.Value,
            Method = method,
            IsGift = gift.IsGift,
            // As he typed it, letter for letter: it is written on a card.
            GiftMessage = gift.IsGift && !string.IsNullOrWhiteSpace(gift.Message) ? gift.Message.ReplaceLineEndings("\n").Trim() : null,
        };

        if (new[] { delivery.BuyerName, delivery.ReceiverName, delivery.City, delivery.Address, delivery.HouseNumber }.Contains(string.Empty))
        {
            return SalesErrors.DetailsMissing;
        }

        return delivery.BuyerName.Length > NameMaxLength
            || delivery.ReceiverName?.Length > NameMaxLength
            || delivery.City.Length > CityMaxLength
            || delivery.Address.Length > AddressMaxLength
            || delivery.HouseNumber.Length > HouseNumberMaxLength
            || delivery.Unit?.Length > UnitMaxLength
            || delivery.GiftMessage?.Length > GiftMessageMaxLength
                ? SalesErrors.DetailsTooLong
                : delivery;
    }

    /// <summary>A postal code as it is kept, ten Latin digits, however it was typed; null when none was.</summary>
    public static Result<string?> PostalCodeIn(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed))
        {
            return Result.Success<string?>(null);
        }

        var code = Digits.ToLatin(typed)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);
        return code.Length == PostalCodeLength && Digits.AreAllLatin(code) ? Result.Success<string?>(code) : SalesErrors.PostalCodeInvalid;
    }
}
