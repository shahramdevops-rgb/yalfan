using Yalfan.Domain.Catalog;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>The word of a group or a print in the store's addresses (task 11.6c, ADR 0090).</summary>
public class AddressWordTests
{
    [Theory]
    [InlineData("Handbags", "handbags")]
    [InlineData("  Shoulder   Bags ", "shoulder-bags")]
    [InlineData("Men's Bags & Totes", "mens-bags-totes")]
    [InlineData("Men\u2019s", "mens")]
    [InlineData("Café – “Gelim”", "cafe-gelim")]
    [InlineData("-- 40 cm / XL!", "40-cm-xl")]
    [InlineData("a?b=c&d,e", "a-b-c-d-e")]
    public void Is_the_english_name_in_small_letters_digits_and_hyphens(string name, string word)
    {
        Assert.Equal(word, AddressWord.From(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("–!")]
    [InlineData("حقيبة")]
    public void Is_none_when_nothing_of_the_name_can_stand_in_an_address(string? name)
    {
        Assert.Null(AddressWord.From(name));
    }
}
