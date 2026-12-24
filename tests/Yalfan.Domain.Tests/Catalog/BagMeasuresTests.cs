using Yalfan.Domain.Catalog;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>How large a bag is, for the store (task 11.5b, ADR 0081).</summary>
public class BagMeasuresTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private static readonly BagMeasures Tote = BagMeasures.Create(40, 32, 12, null).Value;

    private static Product WithoutSizes() => Product.Create(101, "کیف دوشی", null, null, [], Now).Value;

    private static Product WithSizes(params string[] sizes) => Product.Create(102, "کوله مدرسه", null, null, sizes, Now).Value;

    [Fact]
    public void Each_measure_may_be_missing_and_none_at_all_is_none()
    {
        Assert.Equal((40, 32, 12, null), (Tote.Width, Tote.Height, Tote.Depth, Tote.Strap));
        Assert.Equal(BagMeasures.None, BagMeasures.Create(null, null, null, null).Value);
        Assert.NotEqual(BagMeasures.None, BagMeasures.Create(null, null, null, 110).Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-40)]
    [InlineData(BagMeasures.MaxCentimetres + 1)]
    public void A_measure_that_cannot_be_is_refused_whichever_it_is(int wrong)
    {
        Assert.Equal(CatalogErrors.MeasureOutOfRange, BagMeasures.Create(wrong, 32, 12, 110).Error);
        Assert.Equal(CatalogErrors.MeasureOutOfRange, BagMeasures.Create(40, wrong, 12, 110).Error);
        Assert.Equal(CatalogErrors.MeasureOutOfRange, BagMeasures.Create(40, 32, wrong, 110).Error);
        Assert.Equal(CatalogErrors.MeasureOutOfRange, BagMeasures.Create(40, 32, 12, wrong).Error);
        Assert.True(BagMeasures.Create(1, BagMeasures.MaxCentimetres, 1, BagMeasures.MaxCentimetres).IsSuccess);
    }

    [Fact]
    public void A_model_without_sizes_has_its_own_measures()
    {
        var product = WithoutSizes();
        Assert.Equal(BagMeasures.None, product.Measures);

        Assert.True(product.SetMeasures(null, Tote).IsSuccess);
        Assert.Equal(Tote, product.Measures);

        Assert.Equal(CatalogErrors.SizeNotFound, product.SetMeasures(Guid.CreateVersion7(), Tote).Error);
    }

    [Fact]
    public void A_model_with_sizes_is_measured_size_by_size_and_never_as_a_whole()
    {
        var product = WithSizes("کوچک", "بزرگ");

        Assert.True(product.SetMeasures(product.Sizes[1].Id, Tote).IsSuccess);

        Assert.Equal([BagMeasures.None, Tote], product.Sizes.Select(size => size.Measures));
        Assert.Equal(CatalogErrors.MeasuresOfEachSize, product.SetMeasures(null, Tote).Error);
        Assert.Equal(CatalogErrors.SizeNotFound, product.SetMeasures(WithSizes("کوچک").Sizes[0].Id, Tote).Error);
        Assert.Equal(BagMeasures.None, product.Measures);
    }

    [Fact]
    public void The_first_size_of_a_model_takes_its_measures_and_a_further_one_starts_with_none()
    {
        var product = WithoutSizes();
        product.SetMeasures(null, Tote);

        product.AddSize("کوچک", (_, _) => true);
        Assert.Equal(BagMeasures.None, product.Measures);
        Assert.Equal(Tote, product.Sizes[0].Measures);

        product.AddSize("بزرگ", (_, _) => true);
        Assert.Equal([Tote, BagMeasures.None], product.Sizes.Select(size => size.Measures));
    }
}
