using System.Globalization;
using Yalfan.Domain.Catalog;
using static Yalfan.Domain.Catalog.ColourFamily;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>The colours guessed from a bag's photo, for the store's filter and search (ADR 0069).</summary>
public class PhotoColoursTests
{
    private const int Side = 120;

    private static readonly (byte, byte, byte) Sheet = Rgb("#FFFFFF");

    [Theory]
    [InlineData("#111111", Black)]
    [InlineData("#FFFFFF", White)]
    [InlineData("#808080", Grey)]
    [InlineData("#EFE3C8", Cream)]
    [InlineData("#7B4A2A", Brown)]
    [InlineData("#C62828", Red)]
    [InlineData("#F57C00", Orange)]
    [InlineData("#FDD835", Yellow)]
    [InlineData("#2E7D32", Green)]
    [InlineData("#1E88E5", Blue)]
    [InlineData("#1F2A44", Navy)]
    [InlineData("#EC6FA0", Pink)]
    [InlineData("#7B1FA2", Purple)]
    public void Each_colour_is_read_from_the_shade_its_name_usually_means(string shade, ColourFamily family)
    {
        var (red, green, blue) = Rgb(shade);

        Assert.Equal(family, PhotoColours.FamilyOf(red, green, blue));
    }

    [Theory]
    [InlineData("#36454F", Grey)] // charcoal: a dark blue with too little colour is not navy
    [InlineData("#F0F0FA", White)] // a tint so pale it reads as white
    [InlineData("#B5A994", Cream)] // a cream cloth in the shade of its folds, not brown
    [InlineData("#C19A6B", Brown)] // camel, a light brown with colour in it
    [InlineData("#8E4585", Purple)] // plum
    [InlineData("#800020", Red)] // burgundy
    [InlineData("#808000", Green)] // olive
    public void The_shades_between_two_names_go_to_the_one_a_buyer_would_say(string shade, ColourFamily family)
    {
        var (red, green, blue) = Rgb(shade);

        Assert.Equal(family, PhotoColours.FamilyOf(red, green, blue));
    }

    [Fact]
    public void A_bag_on_a_white_sheet_is_read_without_the_sheet()
    {
        var yellow = Rgb("#FDD835");

        var colours = Guess((x, y) => InBag(x, y) ? yellow : Sheet);

        Assert.Equal([Yellow], colours);
    }

    [Fact]
    public void A_bag_of_two_cloths_is_found_under_both()
    {
        var (red, navy) = (Rgb("#C62828"), Rgb("#1F2A44"));

        var colours = Guess((x, y) => !InBag(x, y) ? Sheet : y < Side / 2 ? red : navy);

        Assert.Equal([Red, Navy], colours.Order());
    }

    [Fact]
    public void The_ground_between_the_straps_is_not_the_bag()
    {
        // A yellow ring with the white sheet seen through its middle, as between a bag's two straps.
        var yellow = Rgb("#FDD835");
        static bool InHole(int x, int y) => Math.Abs(x - (Side / 2)) < 18 && Math.Abs(y - (Side / 2)) < 18;

        var colours = Guess((x, y) => InBag(x, y) && !InHole(x, y) ? yellow : Sheet);

        Assert.Equal([Yellow], colours);
    }

    [Fact]
    public void A_small_label_on_a_bag_names_no_colour()
    {
        var (blue, red) = (Rgb("#1E88E5"), Rgb("#C62828"));
        static bool OnLabel(int x, int y) => x is >= 50 and < 62 && y is >= 50 and < 58;

        var colours = Guess((x, y) => !InBag(x, y) ? Sheet : OnLabel(x, y) ? red : blue);

        Assert.Equal([Blue], colours);
    }

    [Fact]
    public void A_print_names_three_of_its_colours_at_most()
    {
        (byte, byte, byte)[] print = [Rgb("#C62828"), Rgb("#FDD835"), Rgb("#2E7D32"), Rgb("#1E88E5")];

        // Squares of four colours, each a quarter of the bag.
        var colours = Guess((x, y) => InBag(x, y) ? print[((x / 6) + (y / 6)) % 4] : Sheet);

        Assert.Equal(PhotoColours.MostColours, colours.Count);
    }

    [Fact]
    public void A_white_bag_on_a_white_sheet_is_still_white()
    {
        // The ground search takes the whole picture, so the whole picture is read.
        Assert.Equal([White], Guess((_, _) => Sheet));
    }

    [Fact]
    public void A_bag_that_fills_the_photo_is_its_own_colour()
    {
        var green = Rgb("#2E7D32");

        Assert.Equal([Green], Guess((_, _) => green));
    }

    [Fact]
    public void Pixels_not_three_bytes_each_for_the_size_given_are_refused()
    {
        Assert.Throws<ArgumentException>(() => PhotoColours.Guess(2, 2, new byte[11]));
    }

    /// <summary>The bag stands in the middle, clear of the top and the sides.</summary>
    private static bool InBag(int x, int y) => x is >= 25 and < Side - 25 && y is >= 25 and < Side - 10;

    private static IReadOnlyList<ColourFamily> Guess(Func<int, int, (byte Red, byte Green, byte Blue)> paint)
    {
        var rgb = new byte[Side * Side * 3];
        for (var y = 0; y < Side; y++)
        {
            for (var x = 0; x < Side; x++)
            {
                var (red, green, blue) = paint(x, y);
                var at = ((y * Side) + x) * 3;
                (rgb[at], rgb[at + 1], rgb[at + 2]) = (red, green, blue);
            }
        }

        return PhotoColours.Guess(Side, Side, rgb);
    }

    private static (byte, byte, byte) Rgb(string hex) =>
        (Channel(hex, 1), Channel(hex, 3), Channel(hex, 5));

    private static byte Channel(string hex, int start) =>
        byte.Parse(hex.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
