using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>The catalog's texts in the store's other languages (task 11.5c, ADR 0084).</summary>
public class StoreLanguageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<Guid, string?> NoSizes = [];

    private static Product Backpack(params string[] sizes) => Product.Create(101, "کوله شهری", "کوله سبک", null, sizes, Now).Value;

    [Fact]
    public void A_name_stands_on_one_line_and_an_empty_one_is_none()
    {
        Assert.Equal("City Backpack", StoreLanguage.Name("  City \t\n Backpack ", Locale.En, 100).Value);
        Assert.Null(StoreLanguage.Name(" \n ", Locale.En, 100).Value);
        Assert.Null(StoreLanguage.Name(null, Locale.Ar, 100).Value);
        Assert.Equal("One.\nTwo.", StoreLanguage.Description(" One.\nTwo. ", Locale.En, 100).Value);
    }

    [Fact]
    public void Arabic_typed_on_a_persian_keyboard_gets_its_own_letters()
    {
        Assert.Equal("حقيبة كبيرة", StoreLanguage.Name("حقیبة کبیرة", Locale.Ar, 100).Value);

        // An alef maksura comes from an Arabic keyboard alone, so it was meant; a size may well be «XL».
        Assert.Equal("ذكرى", StoreLanguage.Name("ذكرى", Locale.Ar, 100).Value);
        Assert.Equal("XL", StoreLanguage.Name("XL", Locale.Ar, 100).Value);
    }

    [Theory]
    [InlineData("کوله شهری")]
    [InlineData("City کوله")]
    [InlineData("Size ۴۰")]
    [InlineData("Tote، large")]
    public void English_with_a_persian_letter_digit_or_mark_in_it_is_refused(string text)
    {
        Assert.Equal(CatalogErrors.TextNotEnglish, StoreLanguage.Name(text, Locale.En, 100).Error);
        Assert.Equal(CatalogErrors.TextNotEnglish, StoreLanguage.Description(text, Locale.En, 100).Error);
        Assert.True(StoreLanguage.Name("Café “Kilim” – 40 cm", Locale.En, 100).IsSuccess);
    }

    [Fact]
    public void The_persian_text_is_not_typed_as_a_translation()
    {
        Assert.Throws<ArgumentException>(() => StoreLanguage.Name("کوله", Locale.Fa, 100));
    }

    [Fact]
    public void A_fabric_or_category_is_named_renamed_and_unnamed_in_one_language_at_a_time()
    {
        var fabric = Fabric.Create("برزنت").Value;

        Assert.True(fabric.Translate(Locale.En, "Canvas").IsSuccess);
        Assert.True(fabric.Translate(Locale.Ar, "قماش").IsSuccess);
        var row = fabric.Names.Single(name => name.Locale == Locale.En);
        Assert.True(fabric.Translate(Locale.En, "Waxed canvas").IsSuccess);

        Assert.Equal("Waxed canvas", fabric.NameIn(Locale.En));
        Assert.Same(row, fabric.Names.Single(name => name.Locale == Locale.En));

        Assert.True(fabric.Translate(Locale.En, " ").IsSuccess);
        Assert.Null(fabric.NameIn(Locale.En));
        Assert.Equal("قماش", fabric.NameIn(Locale.Ar));
        Assert.Equal("برزنت", fabric.PersianName);

        var category = Category.Create(1, "کوله").Value;
        Assert.Equal(CatalogErrors.NameTooLong, category.Translate(Locale.En, new string('a', Category.NameMaxLength + 1)).Error);
        Assert.Null(category.NameIn(Locale.En));
    }

    [Fact]
    public void A_model_has_its_name_description_and_sizes_in_a_language_together()
    {
        var product = Backpack("کوچک", "بزرگ");
        var (small, large) = (product.Sizes[0], product.Sizes[1]);

        Assert.True(product.Translate(Locale.En, "City Backpack", "Light.", new Dictionary<Guid, string?> { [small.Id] = "Small", [large.Id] = "Large" }).IsSuccess);

        Assert.Equal(("City Backpack", "Light."), (product.TextIn(Locale.En)!.Name, product.TextIn(Locale.En)!.Description));
        Assert.Equal(("Small", "Large"), (small.NameIn(Locale.En), large.NameIn(Locale.En)));
        Assert.Null(product.TextIn(Locale.Ar));

        // A size left out keeps its name; an emptied one, and an emptied model, show the Persian again.
        Assert.True(product.Translate(Locale.En, null, null, new Dictionary<Guid, string?> { [small.Id] = "" }).IsSuccess);
        Assert.Null(product.TextIn(Locale.En));
        Assert.Equal((null, "Large"), (small.NameIn(Locale.En), large.NameIn(Locale.En)));
        Assert.Equal(("کوله شهری", "کوله سبک"), (product.PersianName, product.PersianDescription));
    }

    [Fact]
    public void A_description_needs_a_name_in_its_language()
    {
        var product = Backpack();

        Assert.Equal(CatalogErrors.NameRequired, product.Translate(Locale.En, " ", "Light.", NoSizes).Error);
        Assert.True(product.Translate(Locale.En, "City Backpack", null, NoSizes).IsSuccess);
        Assert.Null(product.TextIn(Locale.En)!.Description);
    }

    [Fact]
    public void A_refused_text_leaves_every_other_as_it_was()
    {
        var product = Backpack("کوچک", "بزرگ");
        var (small, large) = (product.Sizes[0], product.Sizes[1]);
        product.Translate(Locale.En, "City Backpack", null, new Dictionary<Guid, string?> { [small.Id] = "Small" });

        foreach (var (error, sizes) in new (Error, Dictionary<Guid, string?>)[]
        {
            (CatalogErrors.TextNotEnglish, new() { [small.Id] = "Tiny", [large.Id] = "بزرگ" }),
            (CatalogErrors.SizeNotFound, new() { [small.Id] = "Tiny", [Guid.CreateVersion7()] = "Large" }),
            // A buyer cannot tell the two apart, whether both are sent or one is there already.
            (CatalogErrors.SizeNameDuplicate, new() { [small.Id] = "Large", [large.Id] = "large" }),
            (CatalogErrors.SizeNameDuplicate, new() { [large.Id] = "Small" }),
        })
        {
            Assert.Equal(error, product.Translate(Locale.En, "Other", "Other.", sizes).Error);
            Assert.Equal(("City Backpack", null), (product.TextIn(Locale.En)!.Name, product.TextIn(Locale.En)!.Description));
            Assert.Equal(("Small", null), (small.NameIn(Locale.En), large.NameIn(Locale.En)));
        }

        // Two sizes may change names with each other in one save.
        product.Translate(Locale.En, "City Backpack", null, new Dictionary<Guid, string?> { [large.Id] = "Large" });
        Assert.True(product.Translate(Locale.En, "City Backpack", null, new Dictionary<Guid, string?> { [small.Id] = "Large", [large.Id] = "Small" }).IsSuccess);
        Assert.Equal(("Large", "Small"), (small.NameIn(Locale.En), large.NameIn(Locale.En)));
    }
}
