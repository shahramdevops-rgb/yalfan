using Yalfan.Domain.Common;
using Yalfan.Domain.Sales;

namespace Yalfan.Domain.Tests.Sales;

/// <summary>Where an order goes, as a buyer types it on a phone (task 12.2, ADR 0100).</summary>
public class OrderDeliveryTests
{
    [Fact]
    public void What_was_typed_is_kept_tidied()
    {
        var delivery = Of(buyer: "  علي  كريمي ", city: " همدان", address: "بلوار ارم،\nکوچه ۳ ", house: " ۱۲/۱ ", unit: " ", postalCode: "۶۵۱۷۸-۵۴۳۲۱").Value;

        Assert.Equal("علی کریمی", delivery.BuyerName);
        Assert.Equal("همدان", delivery.City);
        Assert.Equal("بلوار ارم، کوچه ۳", delivery.Address);
        Assert.Equal(Digits.ToLatin("۱۲/۱"), Digits.ToLatin(delivery.HouseNumber));
        Assert.Null(delivery.Unit);
        Assert.Equal("6517854321", delivery.PostalCode);
        Assert.Null(delivery.ReceiverName);
        Assert.Null(delivery.ReceiverMobile);
        Assert.False(delivery.IsGift);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_postal_code_may_be_left_out(string? typed) => Assert.Null(OrderDelivery.PostalCodeIn(typed).Value);

    [Theory]
    [InlineData("123456789")]
    [InlineData("12345678901")]
    [InlineData("12345abcde")]
    [InlineData("-")]
    public void A_postal_code_that_is_typed_has_ten_digits(string typed) =>
        Assert.Equal(SalesErrors.PostalCodeInvalid, OrderDelivery.PostalCodeIn(typed).Error);

    [Fact]
    public void Each_part_an_address_cannot_do_without_is_asked_for()
    {
        Assert.Equal(SalesErrors.DetailsMissing, Of(buyer: " ").Error);
        Assert.Equal(SalesErrors.DetailsMissing, Of(city: null).Error);
        Assert.Equal(SalesErrors.DetailsMissing, Of(address: "").Error);
        Assert.Equal(SalesErrors.DetailsMissing, Of(house: "").Error);
        Assert.Equal(SalesErrors.DetailsMissing, Of(receiver: (" ", "09181234567")).Error);
    }

    [Fact]
    public void Nothing_is_longer_than_its_place()
    {
        Assert.Equal(SalesErrors.DetailsTooLong, Of(buyer: new string('ا', OrderDelivery.NameMaxLength + 1)).Error);
        Assert.Equal(SalesErrors.DetailsTooLong, Of(city: new string('ا', OrderDelivery.CityMaxLength + 1)).Error);
        Assert.Equal(SalesErrors.DetailsTooLong, Of(address: new string('ا', OrderDelivery.AddressMaxLength + 1)).Error);
        Assert.Equal(SalesErrors.DetailsTooLong, Of(house: new string('1', OrderDelivery.HouseNumberMaxLength + 1)).Error);
        Assert.Equal(SalesErrors.DetailsTooLong, Of(unit: new string('1', OrderDelivery.UnitMaxLength + 1)).Error);
        Assert.Equal(SalesErrors.DetailsTooLong, Of(gift: (true, new string('ا', OrderDelivery.GiftMessageMaxLength + 1))).Error);
    }

    [Fact]
    public void For_someone_else_the_receivers_name_and_mobile_stand_beside_the_buyers()
    {
        var delivery = Of(buyer: "سارا", receiver: ("مریم رضایی", "۰۹۱۸ ۱۲۳ ۴۵۶۷")).Value;

        Assert.Equal("سارا", delivery.BuyerName);
        Assert.Equal("مریم رضایی", delivery.ReceiverName);
        Assert.Equal("09181234567", delivery.ReceiverMobile!.Value);
        Assert.True(Of(receiver: ("مریم", "0812")).IsFailure);
        Assert.True(Of(receiver: ("مریم", null)).IsFailure);
    }

    [Fact]
    public void A_gifts_card_keeps_its_words_and_lines_and_a_parcel_that_is_none_keeps_no_card()
    {
        Assert.Equal("تولدت مبارک\nسارا", Of(gift: (true, " تولدت مبارک\r\nسارا\n")).Value.GiftMessage);
        Assert.Null(Of(gift: (true, "  ")).Value.GiftMessage);
        Assert.True(Of(gift: (true, null)).Value.IsGift);
        Assert.Null(Of(gift: (false, "تولدت مبارک")).Value.GiftMessage);
    }

    [Theory]
    [InlineData(DeliveryMethod.Tipax)]
    [InlineData(DeliveryMethod.Vatan)]
    public void A_gift_goes_by_post_alone(DeliveryMethod method)
    {
        Assert.Equal(SalesErrors.GiftByPostOnly, Of(method: method, gift: (true, null)).Error);
        Assert.True(Of(method: method).IsSuccess);
    }

    private static Result<OrderDelivery> Of(
        string? buyer = "علی کریمی",
        (string?, string?)? receiver = null,
        string? city = "همدان",
        string? address = "بلوار ارم",
        string? house = "12",
        string? unit = null,
        string? postalCode = null,
        DeliveryMethod method = DeliveryMethod.Post,
        (bool, string?) gift = default) =>
        OrderDelivery.Create(buyer, receiver, city, address, house, unit, postalCode, method, gift);
}
