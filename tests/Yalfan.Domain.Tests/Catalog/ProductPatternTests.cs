using Yalfan.Domain.Catalog;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>A model's bags in the store, made by their photos (task 11.4i).</summary>
public class ProductPatternTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Model = Guid.CreateVersion7();

    [Fact]
    public void A_new_bag_is_numbered_after_every_other_of_its_model_and_has_no_fabric_yet()
    {
        var first = ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now);
        var second = ProductPattern.Create(Guid.CreateVersion7(), [first], Model, Now);

        Assert.Equal((1, 2), (first.Number, second.Number));
        Assert.Null(second.FabricId);
    }

    [Fact]
    public void A_number_is_never_given_again_even_after_its_bag_is_gone()
    {
        // The model's bags are given whole, those whose photos were all taken off among them; a gap
        // left by one is never filled, since a buyer may have been told its number.
        var bags = new List<ProductPattern> { ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now) };
        bags.Add(ProductPattern.Create(Guid.CreateVersion7(), bags, Model, Now));
        bags.Add(ProductPattern.Create(Guid.CreateVersion7(), bags, Model, Now));

        Assert.Equal(4, ProductPattern.Create(Guid.CreateVersion7(), [bags[0], bags[2]], Model, Now).Number);
    }

    [Fact]
    public void Bags_of_another_model_are_never_taken_for_this_ones()
    {
        var other = ProductPattern.Create(Guid.CreateVersion7(), [], Guid.CreateVersion7(), Now);

        Assert.Throws<ArgumentException>(() => ProductPattern.Create(Guid.CreateVersion7(), [other], Model, Now));
    }

    [Fact]
    public void Its_fabric_is_said_changed_and_taken_off_again()
    {
        var bag = ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now);
        var suede = Guid.CreateVersion7();

        bag.SetFabric(suede);
        Assert.Equal(suede, bag.FabricId);

        bag.SetFabric(null);
        Assert.Null(bag.FabricId);
    }
}
