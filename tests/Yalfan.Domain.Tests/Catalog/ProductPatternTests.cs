using Yalfan.Domain.Catalog;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>A model's bags in the store, made by their photos (task 11.4i), their colours put right (11.4j).</summary>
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

    [Fact]
    public void Its_prints_are_each_once_at_most_three_and_a_refusal_changes_nothing()
    {
        var bag = ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now);
        // In order, since two ids made in the same millisecond are in none.
        var prints = Enumerable.Range(0, 4).Select(_ => Guid.CreateVersion7()).Order().ToList();
        Assert.Empty(bag.PrintIds);

        Assert.True(bag.SetPrints([prints[1], prints[0], prints[1]]).IsSuccess);
        Assert.Equal([prints[0], prints[1]], bag.PrintIds);

        Assert.Equal(CatalogErrors.TooManyPrints, bag.SetPrints(prints).Error);
        Assert.Equal([prints[0], prints[1]], bag.PrintIds);

        // One kept is the same row still, so the history says only what came and what went.
        var kept = bag.Prints.Single(print => print.PrintId == prints[1]);
        Assert.True(bag.SetPrints([prints[1], prints[2], prints[3]]).IsSuccess);
        Assert.Equal(prints[1..], bag.PrintIds);
        Assert.Same(kept, bag.Prints.Single(print => print.PrintId == prints[1]));

        Assert.True(bag.SetPrints([]).IsSuccess);
        Assert.Empty(bag.Prints);
    }

    [Fact]
    public void Its_colours_are_the_guess_until_the_operator_puts_them_right_and_a_new_guess_never_undoes_him()
    {
        var bag = ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now);
        ColourFamily[] guessed = [ColourFamily.Cream, ColourFamily.Brown];

        Assert.Null(bag.ChosenColours);
        Assert.Equal(guessed, bag.ColoursShown(guessed));

        Assert.True(bag.ChooseColours([ColourFamily.Cream, ColourFamily.Yellow], guessed).IsSuccess);
        Assert.Equal([ColourFamily.Cream, ColourFamily.Yellow], bag.ColoursShown(guessed));

        // Another photo dragged first, with its own guess: his colours stay.
        Assert.Equal([ColourFamily.Cream, ColourFamily.Yellow], bag.ColoursShown([ColourFamily.Grey]));
    }

    [Fact]
    public void The_guess_chosen_again_in_any_order_is_no_correction_and_the_bag_follows_its_first_photo_again()
    {
        var bag = ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now);
        ColourFamily[] guessed = [ColourFamily.Navy, ColourFamily.Pink];
        bag.ChooseColours([ColourFamily.Pink], guessed);

        Assert.True(bag.ChooseColours([ColourFamily.Pink, ColourFamily.Navy], guessed).IsSuccess);

        Assert.Null(bag.ChosenColours);
        Assert.Equal([ColourFamily.Grey], bag.ColoursShown([ColourFamily.Grey]));
    }

    [Fact]
    public void A_bag_is_sold_out_only_when_said_so_and_may_be_sold_again()
    {
        var bag = ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now);
        Assert.False(bag.IsSoldOut);

        bag.SetSoldOut(true);
        Assert.True(bag.IsSoldOut);

        bag.SetSoldOut(false);
        Assert.False(bag.IsSoldOut);
    }

    [Fact]
    public void None_of_the_thirteen_is_a_correction_too_where_the_guess_named_some()
    {
        var bag = ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now);

        Assert.True(bag.ChooseColours([], [ColourFamily.Grey]).IsSuccess);

        Assert.Empty(bag.ColoursShown([ColourFamily.Grey]));
        Assert.NotNull(bag.ChosenColours);
    }

    [Fact]
    public void At_most_three_colours_each_once_as_the_guess_names_and_a_refusal_changes_nothing()
    {
        var bag = ProductPattern.Create(Guid.CreateVersion7(), [], Model, Now);
        ColourFamily[] guessed = [ColourFamily.Red];

        var four = bag.ChooseColours([ColourFamily.Red, ColourFamily.Brown, ColourFamily.Cream, ColourFamily.Black], guessed);
        var twice = bag.ChooseColours([ColourFamily.Red, ColourFamily.Red], guessed);

        Assert.Equal(CatalogErrors.TooManyColours, four.Error);
        Assert.Equal(CatalogErrors.ColoursRepeated, twice.Error);
        Assert.Null(bag.ChosenColours);
        Assert.True(bag.ChooseColours([ColourFamily.Red, ColourFamily.Brown, ColourFamily.Cream], guessed).IsSuccess);
    }
}
