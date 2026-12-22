namespace Yalfan.Domain.Catalog;

/// <summary>
/// Guesses the colours a bag shows from its photo (ADR 0069), for the store's filter and search. The
/// workshop types no colour: in production colour does not matter, and a buyer buys the one in the photo
/// (the developer, 1405/10/01). A guess, which the operator puts right where it is wrong (11.4i).
/// <list type="number">
/// <item>The ground is set aside: what joins the top edge or a side by small steps (a wall, a sheet), and
/// the same colours elsewhere, such as between the straps. Not from the bottom edge, where a bag often
/// stands or is cut off.</item>
/// <item>Each pixel left is given a colour by its lightness, chroma and hue in OKLab, which follows the
/// eye, not by the nearest of some sample shades: a photo's colours are paler and darker than any sample,
/// and a pale pink would be nearest a grey.</item>
/// <item>The middle counts more than the edges, where a bag rarely is.</item>
/// <item>Each colour with a fair share is named, the largest first, up to three: a print has several, and
/// a buyer looking for any of them should find it.</item>
/// </list>
/// Measured on the workshop's photos: right for a bag on a plain ground; weak where a person or a street
/// fills the photo, whose clothes and walls are read as the bag.
/// </summary>
public static class PhotoColours
{
    /// <summary>
    /// The longer side, in pixels, of the copy the guess reads: a print's flowers are still a few pixels
    /// wide, and the whole is read in milliseconds.
    /// </summary>
    public const int SampleSize = 160;

    /// <summary>More would put a bag under every colour of its print.</summary>
    public const int MostColours = 3;

    // A colour named takes at least this share of what is left of the photo, weighted to its middle.
    private const double SmallestShare = 0.12;

    // Two neighbours this close are the same ground; a print's edges are much further apart.
    private const double GroundStep = 0.03;

    // A colour this close to one of the ground's is ground, wherever it is.
    private const double GroundMatch = 0.03;

    // With less than this left, the ground search took the bag too (a white bag on a white sheet, a bag
    // that fills the photo), so the whole photo is read.
    private const double LeastLeft = 0.12;

    // How far from the middle a pixel still counts: at an edge, a quarter of the middle's weight.
    private const double MiddleSpread = 0.3;

    private static readonly int FamilyCount = Enum.GetValues<ColourFamily>().Length;

    /// <summary>
    /// The colours of a photo given as its sRGB pixels, three bytes each, row after row; most first. The
    /// caller makes the copy <see cref="SampleSize"/> pixels on its longer side.
    /// </summary>
    public static IReadOnlyList<ColourFamily> Guess(int width, int height, ReadOnlySpan<byte> rgb)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (rgb.Length != width * height * 3)
        {
            throw new ArgumentException("The pixels are not three bytes each for every pixel of the size given.", nameof(rgb));
        }

        var colours = new Oklab[width * height];
        for (var pixel = 0; pixel < colours.Length; pixel++)
        {
            colours[pixel] = Oklab.FromSrgb(rgb[pixel * 3], rgb[(pixel * 3) + 1], rgb[(pixel * 3) + 2]);
        }

        var ground = Ground(colours, width, height);
        var readGround = ground.Count(isGround => !isGround) < LeastLeft * colours.Length;

        var weights = new double[FamilyCount];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var pixel = (y * width) + x;
                if (ground[pixel] && !readGround)
                {
                    continue;
                }

                var across = ((x + 0.5) / width) - 0.5;
                var down = ((y + 0.5) / height) - 0.5;
                weights[(int)FamilyOf(colours[pixel])] += Math.Exp(-((across * across) + (down * down)) / (2 * MiddleSpread * MiddleSpread));
            }
        }

        var total = weights.Sum();
        var ranked = weights
            .Select((weight, family) => (Family: (ColourFamily)family, Share: weight / total))
            .OrderByDescending(colour => colour.Share)
            .ThenBy(colour => colour.Family)
            .ToList();
        var named = ranked.Where(colour => colour.Share >= SmallestShare).Take(MostColours).Select(colour => colour.Family).ToList();
        return named.Count > 0 ? named : [ranked[0].Family];
    }

    /// <summary>The colour one pixel is read as.</summary>
    public static ColourFamily FamilyOf(byte red, byte green, byte blue) => FamilyOf(Oklab.FromSrgb(red, green, blue));

    /// <summary>
    /// By lightness first, then by hue, the edges between them set on the workshop's photos and on the
    /// shades the names usually mean; a dark pixel of any hue reads as black, a pale one as white or cream.
    /// </summary>
    private static ColourFamily FamilyOf(Oklab colour)
    {
        var (lightness, chroma, hue) = (colour.L, colour.Chroma, colour.Hue);
        if (lightness < 0.25)
        {
            return ColourFamily.Black;
        }

        if (chroma < 0.025)
        {
            return lightness < 0.35 ? ColourFamily.Black : lightness > 0.85 ? ColourFamily.White : ColourFamily.Grey;
        }

        // A tint so pale it reads as white, unless it is warm, which reads as cream.
        if (lightness > 0.9 && chroma < 0.04 && (hue < 45 || hue >= 115))
        {
            return ColourFamily.White;
        }

        if (hue < 20 || hue >= 345)
        {
            return lightness >= 0.5 ? ColourFamily.Pink : ColourFamily.Red;
        }

        if (hue < 45)
        {
            return lightness > 0.75 ? ColourFamily.Pink
                : lightness < 0.45 && chroma < 0.1 ? ColourFamily.Brown
                : ColourFamily.Red;
        }

        if (hue < 75)
        {
            return chroma >= 0.13 && lightness >= 0.6 ? ColourFamily.Orange
                : IsCream(lightness, chroma) ? ColourFamily.Cream
                : ColourFamily.Brown;
        }

        if (hue < 115)
        {
            return YellowsOf(lightness, chroma, hue);
        }

        if (hue < 185)
        {
            return ColourFamily.Green;
        }

        if (hue < 290)
        {
            // A dark blue with too little colour is a dark grey (charcoal), not navy.
            return lightness >= 0.45 ? ColourFamily.Blue
                : chroma >= 0.04 ? ColourFamily.Navy
                : lightness < 0.35 ? ColourFamily.Black
                : ColourFamily.Grey;
        }

        return lightness >= 0.65 ? ColourFamily.Pink : ColourFamily.Purple;
    }

    /// <summary>
    /// A warm colour that is pale, or barely coloured and not dark: a cream cloth in the shade of its own
    /// folds stays cream, where brown would be named on almost every print with a cream ground.
    /// </summary>
    private static bool IsCream(double lightness, double chroma) =>
        (lightness >= 0.78 && chroma < 0.1) || (lightness >= 0.6 && chroma < 0.06);

    /// <summary>Yellow's hues: cream when pale, yellow when strong, olive and khaki when dark.</summary>
    private static ColourFamily YellowsOf(double lightness, double chroma, double hue)
    {
        if (IsCream(lightness, chroma))
        {
            return ColourFamily.Cream;
        }

        if (chroma >= 0.1 && lightness >= 0.62)
        {
            return ColourFamily.Yellow;
        }

        if (lightness < 0.62)
        {
            return hue < 95 ? ColourFamily.Brown : ColourFamily.Green;
        }

        return ColourFamily.Brown;
    }

    /// <summary>Which pixels are the ground the bag stands on or hangs in front of.</summary>
    private static bool[] Ground(Oklab[] colours, int width, int height)
    {
        // Softened first, so the grain of a wall or a marble step does not stop the search at every step.
        var soft = Softened(colours, width, height);
        var ground = new bool[colours.Length];
        var queue = new Queue<int>();

        void Join(int pixel, int from)
        {
            if (!ground[pixel] && (from < 0 || soft[pixel].DistanceTo(soft[from]) < GroundStep))
            {
                ground[pixel] = true;
                queue.Enqueue(pixel);
            }
        }

        for (var x = 0; x < width; x++)
        {
            Join(x, -1);
        }

        for (var y = 1; y < height; y++)
        {
            Join(y * width, -1);
            Join((y * width) + width - 1, -1);
        }

        while (queue.TryDequeue(out var pixel))
        {
            var (y, x) = Math.DivRem(pixel, width);
            if (x > 0)
            {
                Join(pixel - 1, pixel);
            }

            if (x < width - 1)
            {
                Join(pixel + 1, pixel);
            }

            if (y > 0)
            {
                Join(pixel - width, pixel);
            }

            if (y < height - 1)
            {
                Join(pixel + width, pixel);
            }
        }

        var shades = new GroundShades(soft.Where((_, pixel) => ground[pixel]));
        for (var pixel = 0; pixel < soft.Length; pixel++)
        {
            ground[pixel] = ground[pixel] || shades.Holds(soft[pixel]);
        }

        return ground;
    }

    /// <summary>
    /// Each pixel mixed with its neighbours, itself counting most (weights 4, 2 beside it and 1 at its
    /// corners). An even average would blur a bag's edge into steps small enough for the ground search to
    /// cross it.
    /// </summary>
    private static Oklab[] Softened(Oklab[] colours, int width, int height)
    {
        var soft = new Oklab[colours.Length];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                double l = 0, a = 0, b = 0, total = 0;
                for (var row = Math.Max(0, y - 1); row <= Math.Min(height - 1, y + 1); row++)
                {
                    for (var column = Math.Max(0, x - 1); column <= Math.Min(width - 1, x + 1); column++)
                    {
                        var near = colours[(row * width) + column];
                        var weight = (row == y ? 2 : 1) * (column == x ? 2 : 1);
                        (l, a, b, total) = (l + (weight * near.L), a + (weight * near.A), b + (weight * near.B), total + weight);
                    }
                }

                soft[(y * width) + x] = new Oklab(l / total, a / total, b / total);
            }
        }

        return soft;
    }

    /// <summary>
    /// The ground's colours, kept so a pixel is compared only with those near it: one for each small cube
    /// of colour, the cubes in boxes <see cref="GroundMatch"/> wide, and a pixel looks only in its own box
    /// and those around it.
    /// </summary>
    private sealed class GroundShades
    {
        private const double Fine = 0.01;

        private readonly Dictionary<(int, int, int), List<Oklab>> _boxes = [];

        public GroundShades(IEnumerable<Oklab> colours)
        {
            var seen = new HashSet<(int, int, int)>();
            foreach (var colour in colours)
            {
                if (seen.Add(Cube(colour, Fine)))
                {
                    var box = Cube(colour, GroundMatch);
                    if (!_boxes.TryGetValue(box, out var inBox))
                    {
                        _boxes[box] = inBox = [];
                    }

                    inBox.Add(colour);
                }
            }
        }

        public bool Holds(Oklab colour)
        {
            var (l, a, b) = Cube(colour, GroundMatch);
            for (var dl = -1; dl <= 1; dl++)
            {
                for (var da = -1; da <= 1; da++)
                {
                    for (var db = -1; db <= 1; db++)
                    {
                        if (_boxes.TryGetValue((l + dl, a + da, b + db), out var inBox)
                            && inBox.Exists(shade => shade.DistanceTo(colour) < GroundMatch))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static (int, int, int) Cube(Oklab colour, double size) =>
            ((int)Math.Floor(colour.L / size), (int)Math.Floor(colour.A / size), (int)Math.Floor(colour.B / size));
    }

    /// <summary>A colour in OKLab (Björn Ottosson, 2020): distances and hues in it follow what the eye sees.</summary>
    private readonly record struct Oklab(double L, double A, double B)
    {
        private static readonly double[] Linear = [.. Enumerable.Range(0, 256).Select(ToLinear)];

        public double Chroma => Math.Sqrt((A * A) + (B * B));

        /// <summary>In degrees, from 0 to 360: red near 29, yellow near 110, green near 142, blue near 264.</summary>
        public double Hue
        {
            get
            {
                var degrees = Math.Atan2(B, A) * 180 / Math.PI;
                return degrees < 0 ? degrees + 360 : degrees;
            }
        }

        public double DistanceTo(Oklab other)
        {
            var (l, a, b) = (L - other.L, A - other.A, B - other.B);
            return Math.Sqrt((l * l) + (a * a) + (b * b));
        }

        public static Oklab FromSrgb(byte red, byte green, byte blue)
        {
            var (r, g, b) = (Linear[red], Linear[green], Linear[blue]);
            var l = Math.Cbrt((0.4122214708 * r) + (0.5363325363 * g) + (0.0514459929 * b));
            var m = Math.Cbrt((0.2119034982 * r) + (0.6806995451 * g) + (0.1073969566 * b));
            var s = Math.Cbrt((0.0883024619 * r) + (0.2817188376 * g) + (0.6299787005 * b));
            return new Oklab(
                (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s),
                (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s),
                (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s));
        }

        private static double ToLinear(int value)
        {
            var share = value / 255.0;
            return share <= 0.04045 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
        }
    }
}
