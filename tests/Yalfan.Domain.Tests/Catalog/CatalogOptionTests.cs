using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>Category, fabric and print share one shape.</summary>
public class CatalogOptionTests
{
    [Fact]
    public void A_fabric_keeps_its_normalized_name_as_its_only_translation()
    {
        var fabric = Fabric.Create("  مشمع كوبيده ").Value;

        Assert.Equal("مشمع کوبیده", fabric.PersianName);
        Assert.Equal(Locale.Fa, Assert.Single(fabric.Names).Locale);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void A_name_is_required(string? name)
    {
        Assert.Equal(CatalogErrors.NameRequired, Fabric.Create(name).Error);
        Assert.Equal(CatalogErrors.NameRequired, Category.Create(1, name).Error);
        Assert.Equal(CatalogErrors.NameRequired, Print.Create(1, name).Error);
    }

    [Fact]
    public void A_name_has_a_maximum_length()
    {
        Assert.True(Fabric.Create(new string('ر', Fabric.NameMaxLength)).IsSuccess);
        Assert.Equal(CatalogErrors.NameTooLong, Fabric.Create(new string('ر', Fabric.NameMaxLength + 1)).Error);
    }

    [Fact]
    public void Renaming_changes_the_persian_name_in_place()
    {
        var fabric = Fabric.Create("برزنت").Value;
        var row = Assert.Single(fabric.Names);

        Assert.True(fabric.Rename("برزنت ضدآب").IsSuccess);

        Assert.Equal("برزنت ضدآب", fabric.PersianName);
        Assert.Same(row, Assert.Single(fabric.Names));
    }

    [Fact]
    public void A_bad_rename_keeps_the_old_name()
    {
        var category = Category.Create(1, "کوله").Value;

        Assert.Equal(CatalogErrors.NameRequired, category.Rename(" ").Error);
        Assert.Equal("کوله", category.PersianName);
    }

    [Fact]
    public void A_new_category_or_fabric_is_active()
    {
        Assert.True(Category.Create(1, "کوله").Value.IsActive);
        Assert.True(Fabric.Create("برزنت").Value.IsActive);
    }

    [Fact]
    public void A_fabric_is_deactivated_and_activated_again_keeping_its_name()
    {
        var fabric = Fabric.Create("برزنت").Value;

        fabric.Deactivate();
        Assert.False(fabric.IsActive);

        fabric.Activate();
        Assert.True(fabric.IsActive);
        Assert.Equal("برزنت", fabric.PersianName);
    }

    [Fact]
    public void A_category_or_print_keeps_its_number_and_takes_its_word_from_its_english_name()
    {
        var category = Category.Create(3, "کیف دوشی").Value;
        var print = Print.Create(5, "پلنگی").Value;
        Assert.Equal((3, null, 5, null), (category.Number, category.AddressWord, print.Number, print.AddressWord));

        Assert.True(category.Translate(Locale.En, "Shoulder Bags").IsSuccess);
        Assert.True(print.Translate(Locale.En, "Leopard").IsSuccess);
        Assert.Equal(("shoulder-bags", "leopard"), (category.AddressWord, print.AddressWord));

        Assert.True(category.Rename("دوشی").IsSuccess);
        Assert.True(category.Translate(Locale.Ar, "حقائب الكتف").IsSuccess);
        Assert.True(category.Translate(Locale.En, "Crossbody").IsSuccess);
        Assert.True(print.Translate(Locale.En, null).IsSuccess);
        Assert.Equal((3, "crossbody", 5, null), (category.Number, category.AddressWord, print.Number, print.AddressWord));

        Assert.Throws<ArgumentOutOfRangeException>(() => Category.Create(0, "کوله"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Print.Create(0, "گلیم"));
    }

    [Fact]
    public void A_category_is_deactivated_the_same_way()
    {
        var category = Category.Create(1, "کوله").Value;

        category.Deactivate();

        Assert.False(category.IsActive);
    }

    [Fact]
    public void A_print_is_named_normalized_renamed_and_switched_off_and_on_the_same_way()
    {
        var print = Print.Create(1, "  پلنگي ").Value;
        Assert.True(print.IsActive);
        Assert.Equal("پلنگی", print.PersianName);
        Assert.Equal(CatalogErrors.NameTooLong, print.Rename(new string('ر', Print.NameMaxLength + 1)).Error);

        Assert.True(print.Rename("گلیم").IsSuccess);
        Assert.True(print.Translate(Locale.En, "Kilim").IsSuccess);
        print.Deactivate();
        Assert.False(print.IsActive);
        print.Activate();

        Assert.True(print.IsActive);
        Assert.Equal(("گلیم", "Kilim", null), (print.PersianName, print.NameIn(Locale.En), print.NameIn(Locale.Ar)));
    }
}
