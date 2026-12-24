using System.Globalization;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>Changing a model after it was entered (task 1.6.2, ADR 0023).</summary>
public class ProductEditTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    private static Product WithoutSizes() => Product.Create(101, "کیف دوشی", null, null, [], Now).Value;

    private static Product WithSizes(params string[] sizes) => Product.Create(102, "کوله مدرسه", null, null, sizes, Now).Value;

    [Fact]
    public void Name_description_and_category_are_changed_but_not_the_number()
    {
        var product = Product.Create(105, "کیف", "قدیمی", Guid.CreateVersion7(), [], Now).Value;
        var category = Guid.CreateVersion7();

        Assert.True(product.Update(" كيف  کمری ", "  دو جیب ", category).IsSuccess);

        Assert.Equal("کیف کمری", product.PersianName);
        Assert.Equal("دو جیب", product.PersianDescription);
        Assert.Equal(category, product.CategoryId);
        Assert.Equal(105, product.Number);
    }

    [Fact]
    public void A_new_model_is_not_in_the_store_until_turned_on_and_the_switch_is_its_own()
    {
        var product = WithoutSizes();

        Assert.False(product.IsInStore);

        product.SetInStore(true);
        product.Deactivate();

        // Each switch keeps its own state: activating the model again brings it back to the store.
        Assert.True(product.IsInStore);
        Assert.False(product.IsActive);

        product.SetInStore(false);

        Assert.False(product.IsInStore);
    }

    [Fact]
    public void A_model_has_no_price_until_one_is_typed_and_none_again_once_it_is_removed()
    {
        var product = WithoutSizes();
        Assert.Null(product.Price);

        Assert.True(product.SetPrice(Money.Rial(38_000_000)).IsSuccess);
        Assert.Equal(Money.Rial(38_000_000), product.Price);

        Assert.True(product.SetPrice(null).IsSuccess);
        Assert.Null(product.Price);
    }

    [Fact]
    public void A_price_is_more_than_zero_and_at_most_fifteen_digits_and_a_refused_one_changes_nothing()
    {
        var product = WithoutSizes();
        Assert.True(product.SetPrice(Money.Rial(Product.MaxPrice)).IsSuccess);

        Assert.Equal(CatalogErrors.PriceNotPositive, product.SetPrice(Money.Rial(0)).Error);
        Assert.Equal(CatalogErrors.PriceNotPositive, product.SetPrice(Money.Rial(-1)).Error);
        Assert.Equal(CatalogErrors.PriceTooLarge, product.SetPrice(Money.Rial(Product.MaxPrice + 1)).Error);

        Assert.Equal(Money.Rial(Product.MaxPrice), product.Price);
    }

    [Fact]
    public void A_price_in_another_currency_is_a_bug()
    {
        Assert.Throws<ArgumentException>(() => WithoutSizes().SetPrice(new Money(100, Currency.FromCode("USD").Value)));
    }

    [Fact]
    public void An_emptied_description_and_category_are_removed()
    {
        var product = Product.Create(101, "کیف", "قدیمی", Guid.CreateVersion7(), [], Now).Value;

        product.Update("کیف", "  ", null);

        Assert.Null(product.PersianDescription);
        Assert.Null(product.CategoryId);
    }

    [Fact]
    public void A_refused_change_leaves_the_model_as_it_was()
    {
        var product = Product.Create(101, "کیف", "قدیمی", null, [], Now).Value;

        Assert.Equal(CatalogErrors.NameRequired, product.Update(" ", "تازه", null).Error);
        Assert.Equal(
            CatalogErrors.DescriptionTooLong,
            product.Update("کیف تازه", new string('ک', Product.DescriptionMaxLength + 1), null).Error);

        Assert.Equal("کیف", product.PersianName);
        Assert.Equal("قدیمی", product.PersianDescription);
    }

    [Fact]
    public void A_deactivated_model_takes_no_new_size_until_it_is_activated_again()
    {
        var product = WithSizes("کوچک");

        product.Deactivate();

        Assert.False(product.IsActive);
        Assert.Equal(CatalogErrors.ProductInactive, product.AddSize("بزرگ").Error);
        Assert.Equal(["کوچک"], product.Sizes.Select(s => s.PersianName));

        product.Activate();

        Assert.True(product.IsActive);
        Assert.True(product.AddSize("بزرگ").IsSuccess);
    }

    [Fact]
    public void A_model_that_had_no_sizes_takes_its_first()
    {
        var product = WithoutSizes();

        var medium = product.AddSize(" متوسط ").Value;

        Assert.True(product.HasSizes);
        Assert.Equal("متوسط", medium.PersianName);
        Assert.Equal(1, medium.Position);
    }

    [Fact]
    public void A_further_size_goes_to_the_end()
    {
        var product = WithSizes("کوچک", "بزرگ");

        var medium = product.AddSize("متوسط").Value;

        Assert.Equal(3, medium.Position);
        Assert.Equal(["کوچک", "بزرگ", "متوسط"], product.Sizes.Select(s => s.PersianName));
    }

    [Fact]
    public void A_new_size_is_checked_like_the_typed_ones()
    {
        var product = WithSizes("کوچک", "بزرگ");

        Assert.Equal(CatalogErrors.SizeNameDuplicate, product.AddSize(" بزرگ ").Error);
        Assert.Equal(CatalogErrors.NameRequired, product.AddSize(" ").Error);
        Assert.Equal(CatalogErrors.NameTooLong, product.AddSize(new string('ک', ProductSize.NameMaxLength + 1)).Error);
        Assert.Equal(2, product.Sizes.Count);
    }

    [Fact]
    public void A_model_has_at_most_twenty_sizes()
    {
        var product = WithSizes(
            Enumerable.Range(1, Product.MaxSizes).Select(n => string.Create(CultureInfo.InvariantCulture, $"سایز {n}")).ToArray());

        Assert.Equal(CatalogErrors.TooManySizes, product.AddSize("یکی دیگر").Error);
    }

    [Fact]
    public void A_size_is_renamed_and_stays_unique_within_the_model()
    {
        var product = WithSizes("کوچک", "بزرگ");
        var small = product.Sizes[0].Id;

        Assert.True(product.RenameSize(small, " كوچك‌تر ").IsSuccess);
        Assert.Equal("کوچک‌تر", product.Sizes[0].PersianName);

        Assert.Equal(CatalogErrors.SizeNameDuplicate, product.RenameSize(small, "بزرگ").Error);
        Assert.Equal(CatalogErrors.NameRequired, product.RenameSize(small, "").Error);
        Assert.Equal(CatalogErrors.SizeNotFound, product.RenameSize(Guid.CreateVersion7(), "میانه").Error);
        Assert.Equal("کوچک‌تر", product.Sizes[0].PersianName);
    }

    [Fact]
    public void Renaming_a_size_to_its_own_name_is_not_a_duplicate()
    {
        var product = WithSizes("کوچک", "بزرگ");

        Assert.True(product.RenameSize(product.Sizes[1].Id, "بزرگ").IsSuccess);
    }

    [Fact]
    public void Sizes_are_put_in_the_dragged_order()
    {
        var product = WithSizes("کوچک", "بزرگ", "متوسط");
        var ids = product.Sizes.Select(s => s.Id).ToList();

        Assert.True(product.ReorderSizes([ids[0], ids[2], ids[1]]).IsSuccess);

        Assert.Equal(["کوچک", "متوسط", "بزرگ"], product.Sizes.Select(s => s.PersianName));
        Assert.Equal([1, 2, 3], product.Sizes.Select(s => s.Position));
    }

    [Fact]
    public void An_order_that_does_not_name_every_size_once_changes_nothing()
    {
        var product = WithSizes("کوچک", "بزرگ");
        var ids = product.Sizes.Select(s => s.Id).ToList();

        Assert.Equal(CatalogErrors.SizeOrderOutdated, product.ReorderSizes([ids[1]]).Error);
        Assert.Equal(CatalogErrors.SizeOrderOutdated, product.ReorderSizes([ids[1], ids[1]]).Error);
        Assert.Equal(CatalogErrors.SizeOrderOutdated, product.ReorderSizes([ids[1], Guid.CreateVersion7()]).Error);
        Assert.Equal(CatalogErrors.SizeOrderOutdated, product.ReorderSizes([ids[1], ids[0], Guid.CreateVersion7()]).Error);

        Assert.Equal(["کوچک", "بزرگ"], product.Sizes.Select(s => s.PersianName));
    }

    [Fact]
    public void A_deactivated_model_may_still_have_its_sizes_corrected()
    {
        var product = WithSizes("کوچک", "بزرگ");
        var ids = product.Sizes.Select(s => s.Id).ToList();
        product.Deactivate();

        Assert.True(product.RenameSize(ids[0], "خرد").IsSuccess);
        Assert.True(product.ReorderSizes([ids[1], ids[0]]).IsSuccess);
    }
}
