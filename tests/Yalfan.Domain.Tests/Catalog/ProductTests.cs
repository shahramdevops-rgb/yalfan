using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Domain.Tests.Catalog;

public class ProductTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);

    private static Product WithSizes(params string[] sizes) =>
        Product.Create(101, "کوله مدرسه", null, null, sizes, Now).Value;

    [Fact]
    public void A_new_model_is_active_with_its_number_and_persian_text()
    {
        var category = Guid.CreateVersion7();

        var product = Product.Create(105, " كيف  دوشی ", "  چرم طبیعی ", category, [], Now).Value;

        Assert.Equal(105, product.Number);
        Assert.Equal("کیف دوشی", product.PersianName);
        Assert.Equal("چرم طبیعی", product.PersianDescription);
        Assert.Equal(category, product.CategoryId);
        Assert.True(product.IsActive);
        Assert.Equal(Now, product.CreatedAt);
        Assert.Equal(Locale.Fa, Assert.Single(product.Translations).Locale);
        Assert.False(product.HasSizes);
    }

    [Fact]
    public void An_empty_description_is_stored_as_none()
    {
        Assert.Null(Product.Create(101, "کیف", "   ", null, [], Now).Value.PersianDescription);
    }

    [Fact]
    public void Name_and_description_are_checked()
    {
        Assert.Equal(CatalogErrors.NameRequired, Product.Create(101, " ", null, null, [], Now).Error);
        Assert.Equal(
            CatalogErrors.NameTooLong,
            Product.Create(101, new string('ک', Product.NameMaxLength + 1), null, null, [], Now).Error);
        Assert.Equal(
            CatalogErrors.DescriptionTooLong,
            Product.Create(101, "کیف", new string('ک', Product.DescriptionMaxLength + 1), null, [], Now).Error);
    }

    [Fact]
    public void Sizes_keep_the_order_they_were_typed_in()
    {
        var product = WithSizes("کوچک", "متوسط", "بزرگ");

        Assert.True(product.HasSizes);
        Assert.Equal(["کوچک", "متوسط", "بزرگ"], product.Sizes.Select(s => s.PersianName));
        Assert.Equal([1, 2, 3], product.Sizes.Select(s => s.Position));
    }

    [Fact]
    public void Two_sizes_of_one_model_cannot_share_a_name()
    {
        Assert.Equal(
            CatalogErrors.SizeNameDuplicate,
            Product.Create(101, "کوله", null, null, ["بزرگ", " بزرگ "], Now).Error);
    }

    [Fact]
    public void A_size_needs_a_name()
    {
        Assert.Equal(CatalogErrors.NameRequired, Product.Create(101, "کوله", null, null, ["کوچک", ""], Now).Error);
    }
}
