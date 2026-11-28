using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Domain.Tests.Production;

public class ProductPartTests
{
    private static readonly Guid Model = Guid.CreateVersion7();
    private static readonly Guid Sewing = Guid.CreateVersion7();
    private static readonly Guid HandleSewing = Guid.CreateVersion7();

    private static ProductPart Outside(List<ProductPart> parts, string name, Guid? stageId = null)
    {
        var part = ProductPart.Add(parts, Model, name, PartPlace.Outside, stageId ?? Sewing).Value;
        parts.Add(part);
        return part;
    }

    private static ProductPart Inside(List<ProductPart> parts, string name)
    {
        var part = ProductPart.Add(parts, Model, name, PartPlace.Inside, stageId: null).Value;
        parts.Add(part);
        return part;
    }

    [Fact]
    public void A_new_model_starts_with_the_three_inside_parts_in_the_order_of_the_work()
    {
        var parts = ProductPart.WorkshopParts(Model);

        Assert.Equal(["اتوکاری", "یراق‌آلات و نصب", "بسته‌بندی"], parts.Select(part => part.Name));
        Assert.All(parts, part =>
        {
            Assert.Equal(Model, part.ProductId);
            Assert.Equal(PartPlace.Inside, part.Place);
            Assert.Null(part.StageId);
            Assert.True(part.IsActive);
        });
        Assert.Equal([1, 2, 3], parts.Select(part => part.Position));
    }

    [Fact]
    public void The_workshop_part_names_are_stored_as_a_typed_name_would_be()
    {
        // Otherwise the same name typed by the operator would not be found as taken.
        Assert.All(ProductPart.WorkshopPartNames, name => Assert.Equal(PersianText.Normalize(name), name));
    }

    [Fact]
    public void An_outside_part_names_its_kind_of_work()
    {
        var part = ProductPart.Add([], Model, "  تنه   كيف ", PartPlace.Outside, Sewing).Value;

        Assert.Equal("تنه کیف", part.Name);
        Assert.Equal(PartPlace.Outside, part.Place);
        Assert.Equal(Sewing, part.StageId);
        Assert.True(part.IsActive);
        Assert.Equal(1, part.Position);
    }

    [Fact]
    public void An_outside_part_without_a_kind_of_work_is_refused()
    {
        Assert.Equal(ProductionErrors.PartStageRequired, ProductPart.Add([], Model, "تنه", PartPlace.Outside, null).Error);
        Assert.Equal(ProductionErrors.PartStageRequired, ProductPart.Add([], Model, "تنه", PartPlace.Outside, Guid.Empty).Error);
    }

    [Fact]
    public void An_inside_part_names_no_kind_of_work()
    {
        Assert.Equal(ProductionErrors.PartStageNotAllowed, ProductPart.Add([], Model, "اتوکاری", PartPlace.Inside, Sewing).Error);
        Assert.Null(ProductPart.Add([], Model, "اتوکاری", PartPlace.Inside, null).Value.StageId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void A_name_is_required(string? name)
    {
        Assert.Equal(ProductionErrors.NameRequired, ProductPart.Add([], Model, name, PartPlace.Inside, null).Error);
    }

    [Fact]
    public void A_name_has_a_maximum_length()
    {
        Assert.True(ProductPart.Add([], Model, new string('ر', ProductPart.NameMaxLength), PartPlace.Inside, null).IsSuccess);
        Assert.Equal(
            ProductionErrors.NameTooLong,
            ProductPart.Add([], Model, new string('ر', ProductPart.NameMaxLength + 1), PartPlace.Inside, null).Error);
    }

    [Fact]
    public void A_name_is_used_once_among_the_active_parts_of_a_model_whatever_their_side()
    {
        List<ProductPart> parts = [];
        Outside(parts, "دسته");

        Assert.Equal(ProductionErrors.PartNameTaken, ProductPart.Add(parts, Model, "دسته", PartPlace.Outside, Sewing).Error);
        Assert.Equal(ProductionErrors.PartNameTaken, ProductPart.Add(parts, Model, " دسته ", PartPlace.Inside, null).Error);
    }

    [Fact]
    public void A_part_on_the_wrong_side_is_switched_off_and_added_again_under_its_name()
    {
        List<ProductPart> parts = [];
        var wrong = Inside(parts, "دسته");
        wrong.Deactivate();

        var right = ProductPart.Add(parts, Model, "دسته", PartPlace.Outside, Sewing);

        Assert.True(right.IsSuccess);
        Assert.Equal(PartPlace.Outside, right.Value.Place);
    }

    [Fact]
    public void A_model_has_at_most_its_maximum_of_parts_switched_off_ones_included()
    {
        List<ProductPart> parts = [];
        for (var index = 0; index < ProductPart.MaxPerProduct; index++)
        {
            Inside(parts, $"قسمت {index}").Deactivate();
        }

        Assert.Equal(ProductionErrors.TooManyParts, ProductPart.Add(parts, Model, "تنه", PartPlace.Outside, Sewing).Error);
    }

    [Fact]
    public void A_new_part_goes_to_the_end_of_its_own_side()
    {
        List<ProductPart> parts = [.. ProductPart.WorkshopParts(Model)];

        var body = Outside(parts, "تنه");
        var handle = Outside(parts, "دسته");
        var thread = Inside(parts, "نخ‌گیری");

        Assert.Equal(1, body.Position);
        Assert.Equal(2, handle.Position);
        Assert.Equal(4, thread.Position);
        Assert.Equal(
            ["تنه", "دسته", "اتوکاری", "یراق‌آلات و نصب", "بسته‌بندی", "نخ‌گیری"],
            ProductPart.InOrder(parts).Select(part => part.Name));
    }

    [Fact]
    public void The_rules_take_the_parts_of_one_model_only()
    {
        List<ProductPart> otherModel = [.. ProductPart.WorkshopParts(Guid.CreateVersion7())];

        Assert.Throws<ArgumentException>(() => ProductPart.Add(otherModel, Model, "تنه", PartPlace.Outside, Sewing));
    }

    [Fact]
    public void Renaming_normalizes_the_new_name()
    {
        List<ProductPart> parts = [];
        var part = Outside(parts, "تنه");

        Assert.True(part.Rename(parts, " تنه   بیرونی ").IsSuccess);

        Assert.Equal("تنه بیرونی", part.Name);
    }

    [Fact]
    public void A_part_cannot_take_the_name_of_another_active_part()
    {
        List<ProductPart> parts = [];
        Outside(parts, "تنه");
        var handle = Outside(parts, "دسته");

        Assert.Equal(ProductionErrors.PartNameTaken, handle.Rename(parts, "تنه").Error);
        Assert.Equal("دسته", handle.Name);
    }

    [Fact]
    public void A_part_may_keep_its_own_name_or_take_a_switched_off_part_s_name()
    {
        List<ProductPart> parts = [];
        var body = Outside(parts, "تنه");
        var pocket = Outside(parts, "جیب");
        pocket.Deactivate();

        Assert.True(body.Rename(parts, "تنه").IsSuccess);
        Assert.True(body.Rename(parts, "جیب").IsSuccess);
    }

    [Fact]
    public void A_bad_rename_keeps_the_old_name()
    {
        List<ProductPart> parts = [];
        var part = Outside(parts, "تنه");

        Assert.Equal(ProductionErrors.NameTooLong, part.Rename(parts, new string('ر', ProductPart.NameMaxLength + 1)).Error);
        Assert.Equal("تنه", part.Name);
    }

    [Fact]
    public void An_outside_part_takes_another_kind_of_work()
    {
        List<ProductPart> parts = [];
        var handle = Outside(parts, "دسته");

        Assert.True(handle.ChangeStage(HandleSewing).IsSuccess);

        Assert.Equal(HandleSewing, handle.StageId);
    }

    [Fact]
    public void An_inside_part_takes_no_kind_of_work()
    {
        var ironing = ProductPart.WorkshopParts(Model)[0];

        Assert.Equal(ProductionErrors.PartInside, ironing.ChangeStage(Sewing).Error);
        Assert.Null(ironing.StageId);
    }

    [Fact]
    public void A_switched_off_part_comes_back_unless_its_name_was_taken_meanwhile()
    {
        List<ProductPart> parts = [];
        var first = Outside(parts, "دسته");
        first.Deactivate();
        Assert.False(first.IsActive);

        var second = Outside(parts, "دسته");
        Assert.Equal(ProductionErrors.PartNameTaken, first.Activate(parts).Error);
        Assert.False(first.IsActive);

        second.Deactivate();
        Assert.True(first.Activate(parts).IsSuccess);
        Assert.True(first.IsActive);
    }

    [Fact]
    public void Switching_on_an_active_part_changes_nothing()
    {
        List<ProductPart> parts = [];
        var part = Outside(parts, "تنه");

        Assert.True(part.Activate(parts).IsSuccess);
        Assert.True(part.IsActive);
    }

    [Fact]
    public void Reordering_puts_each_part_in_its_place_among_its_own_side()
    {
        List<ProductPart> parts = [.. ProductPart.WorkshopParts(Model)];
        var body = Outside(parts, "تنه");
        var handle = Outside(parts, "دسته");
        var (ironing, hardware, packing) = (parts[0], parts[1], parts[2]);

        // Sent mixed, as no screen sends them: each side still keeps the order it was given.
        var reordered = ProductPart.Reorder(parts, [packing.Id, handle.Id, ironing.Id, body.Id, hardware.Id]);

        Assert.True(reordered.IsSuccess);
        Assert.Equal(["دسته", "تنه", "بسته‌بندی", "اتوکاری", "یراق‌آلات و نصب"], ProductPart.InOrder(parts).Select(part => part.Name));
        Assert.Equal((1, 2), (handle.Position, body.Position));
        Assert.Equal((1, 2, 3), (packing.Position, ironing.Position, hardware.Position));
    }

    [Fact]
    public void An_order_made_from_an_old_copy_changes_nothing()
    {
        List<ProductPart> parts = [.. ProductPart.WorkshopParts(Model)];
        var before = parts.Select(part => part.Position).ToList();
        var stranger = Guid.CreateVersion7();

        Assert.Equal(ProductionErrors.PartOrderOutdated, ProductPart.Reorder(parts, [parts[2].Id, parts[1].Id]).Error);
        Assert.Equal(ProductionErrors.PartOrderOutdated, ProductPart.Reorder(parts, [parts[2].Id, parts[1].Id, stranger]).Error);
        Assert.Equal(ProductionErrors.PartOrderOutdated, ProductPart.Reorder(parts, [parts[2].Id, parts[2].Id, parts[0].Id]).Error);
        Assert.Equal(before, parts.Select(part => part.Position));
    }
}
