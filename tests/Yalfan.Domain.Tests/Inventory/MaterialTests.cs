using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Domain.Tests.Inventory;

public class MaterialTests
{
    [Fact]
    public void A_new_material_is_active_with_its_name_normalized()
    {
        var material = Material.Create("  سر زيپ   فلزي ", "piece", 200).Value;

        Assert.Equal("سر زیپ فلزی", material.Name);
        Assert.Equal(Unit.Piece, material.Unit);
        Assert.Equal(200, material.LowLevel);
        Assert.True(material.IsActive);
    }

    [Theory]
    [InlineData("زیپ نمرهٔ ۵")]
    [InlineData("زیپ نمرهٔ 5")]
    [InlineData("زیپ نمرهٔ ٥")]
    public void A_names_digits_are_persian_whichever_keyboard_typed_them(string typed)
    {
        Assert.Equal("زیپ نمرهٔ ۵", Material.Create(typed, "metre", null).Value.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void A_name_is_required(string? name)
    {
        Assert.Equal(InventoryErrors.NameRequired, Material.Create(name, "piece", null).Error);
    }

    [Fact]
    public void A_name_has_a_maximum_length()
    {
        Assert.True(Material.Create(new string('ر', Material.NameMaxLength), "piece", null).IsSuccess);
        Assert.Equal(
            InventoryErrors.NameTooLong,
            Material.Create(new string('ر', Material.NameMaxLength + 1), "piece", null).Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("متر")]
    [InlineData("gallon")]
    public void A_unit_is_one_the_workshop_counts_in(string? unit)
    {
        Assert.Equal(InventoryErrors.UnitUnknown, Material.Create("زیپ", unit, null).Error);
    }

    [Fact]
    public void Every_unit_is_found_by_its_own_code()
    {
        Assert.Equal(MaterialUnits.All.Count, MaterialUnits.All.Select(unit => unit.Code).Distinct().Count());
        Assert.All(MaterialUnits.All, unit => Assert.Same(unit, MaterialUnits.Find(unit.Code)));
    }

    [Theory]
    [InlineData("piece", "20", true)]
    [InlineData("piece", "2.5", false)]
    [InlineData("metre", "2.25", true)]
    [InlineData("metre", "2.255", false)]
    [InlineData("roll", "0.5", true)]
    [InlineData("roll", "0.25", false)]
    [InlineData("kilogram", "0.125", true)]
    [InlineData("pack", "1.5", false)]
    [InlineData("spool", "1.5", false)]
    public void A_low_level_is_no_finer_than_the_unit_is_divided(string unit, string level, bool allowed)
    {
        var created = Material.Create("آستر", unit, decimal.Parse(level, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(allowed, created.IsSuccess);
        if (!allowed)
        {
            Assert.Equal(QuantityErrors.TooPrecise, created.Error);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1_000_001)]
    public void A_low_level_is_above_zero_and_not_beyond_the_most(int level)
    {
        Assert.Equal(InventoryErrors.LowLevelOutOfRange, Material.Create("نخ", "spool", level).Error);
    }

    [Fact]
    public void A_level_the_new_unit_cannot_hold_changes_nothing()
    {
        var material = Material.Create("زیپ", "metre", 2.5m).Value;

        var described = material.Describe("زیپ نمرهٔ ۵", "piece", 2.5m);

        Assert.Equal(QuantityErrors.TooPrecise, described.Error);
        Assert.Equal("زیپ", material.Name);
        Assert.Equal(MaterialUnits.Metre, material.Unit);
    }

    [Fact]
    public void A_low_level_is_taken_off_by_leaving_it_empty()
    {
        var material = Material.Create("سوزن", "pack", 3).Value;

        Assert.True(material.Describe("سوزن", "pack", null).IsSuccess);

        Assert.Null(material.LowLevel);
    }

    [Fact]
    public void A_material_is_switched_off_and_on()
    {
        var material = Material.Create("آرم", "piece", null).Value;

        material.Deactivate();
        Assert.False(material.IsActive);

        material.Activate();
        Assert.True(material.IsActive);
    }
}
