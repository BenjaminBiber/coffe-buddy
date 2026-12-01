namespace CoffeeBuddy.Avatar.Rig;

/// <summary>Farben, Materialcodes und Rundung wie in tools/sprite-lab/rig.js (Z. 7–57).</summary>
internal static class RigColors
{
    public const int W = 80;                                                   // rig.js Z. 7
    public const int Skin = 0, Hair = 1, Top = 2, Pants = 3, Shoes = 4, Acc = 5; // rig.js Z. 8

    // rig.js Z. 10–18 – die Reihenfolge bestimmt die Codes (64 + Index)
    private static readonly (string Name, string Hex)[] FxTable =
    [
        ("white", "#ffffff"), ("eye", "#1c1418"), ("mouth", "#8c3b2e"), ("tongue", "#e8787a"),
        ("mug1", "#fffbef"), ("mug2", "#e4dbd4"), ("mug3", "#b0a5aa"), ("mugO", "#4a3a3e"), ("coffee", "#54342c"),
        ("gl1", "#f2fbff"), ("gl2", "#bfe3f2"), ("gl3", "#7fbcd9"), ("glO", "#3d6f8e"),
        ("cig1", "#fbf7f0"), ("cig2", "#cfc4b8"), ("cigF", "#e0a35c"), ("ember", "#f2643a"),
        ("br1", "#f6d28e"), ("br2", "#d49a4e"), ("brO", "#6e4420"), ("lettuce", "#8fce6a"), ("ham", "#e8787a"),
        ("frame", "#2a2028"), ("sun", "#2a2430"), ("sunHi", "#5a5066"), ("cord", "#f4f0ea"),
        ("blush", "#f59a78"), ("gold", "#f2c14e"), ("gemR", "#d8434e"), ("gemB", "#4a8ee0"),
        ("spot", "#3a3436"),
        ("beer1", "#f6c445"), ("beer2", "#d9922a"), ("beerHi", "#fde9a0"), ("foam", "#fffdf4"), ("beerO", "#7a4c1c"),
        ("can1", "#f6f8fa"), ("can2", "#cdd4da"), ("canS", "#a7b0b8"), ("canK", "#8c97a2"), ("canO", "#3e4650"),
        ("cola1", "#8a3e28"), ("cola2", "#3a1c14"), ("colaO", "#24140f"), ("red", "#d8343c"),
        ("mate1", "#f4c860"), ("mate2", "#d2902e"), ("mateO", "#5a3a14"), ("mateL", "#f6e7a8"), ("blue", "#3c64b4"),
        ("tea", "#a8642a"), ("teaStr", "#9c8a74"),
        ("heartO", "#8c1c3a"), ("heart1", "#ff9ab8"), ("heart2", "#e8506e"), ("red3d", "#e04a5a"), ("cyan3d", "#3cb4e0"), ("brow", "#6a3a24"),
        ("lei1", "#f06a9a"), ("lei2", "#fbd25a"),
        ("dough1", "#e8b070"), ("doughO", "#7a4a24"), ("icing", "#f28cb4"), ("icingHi", "#fcc6dc"),
        ("cone1", "#e8b468"), ("cone2", "#c88a40"), ("scoop1", "#f6a6b8"), ("scoop2", "#8a5236"), ("scoopO", "#5a2e2a"),
        ("cheese", "#f8d054"), ("cheeseHi", "#fdeaa0"), ("sauce", "#d8502e"), ("crust", "#d9984a"),
        ("cocktail1", "#ffa24a"), ("cocktail2", "#f0603e"), ("lime", "#9ad04a"),
        ("wine1", "#9c2042"), ("wine2", "#6a1430"), ("wineHi", "#d8607a"), ("champ1", "#f8e08a"), ("champ2", "#e8c050"),
        ("shake1", "#f8c8d8"), ("shake2", "#e898b4"), ("boba", "#3a2420"), ("mtea1", "#e8c8a0"), ("mtea2", "#c8a070"), ("oj1", "#ffb030"), ("oj2", "#f08a1c"),
        ("syr1", "#e8f4fa"), ("syrL", "#7ad0e8"), ("syrO", "#4a5a68"), ("needle", "#c8d0d8"), ("screen", "#6ac0f0"), ("screenHi", "#c8ecff"),
        ("crois1", "#f0b860"), ("crois2", "#c87c34"), ("ban1", "#fbe36a"), ("ban2", "#e0b838"), ("banO", "#7a5a1c"),
        ("lip", "#c8283c"), ("avi1", "#6a5040"), ("avi2", "#4a3428"), ("ski1", "#ffb040"), ("ski2", "#e86a2a"),
    ];

    private static readonly Dictionary<string, int> FxIndex =
        FxTable.Select((f, i) => (f.Name, i)).ToDictionary(f => f.Name, f => f.i);

    /// <summary>FXRGB (rig.js Z. 472).</summary>
    public static readonly int[][] FxRgb = FxTable.Select(f => HexRgb(f.Hex)).ToArray();

    /// <summary>fx(n) (rig.js Z. 19).</summary>
    public static int Fx(string name) => 64 + FxIndex[name];

    /// <summary>code, matOf, toneOf (rig.js Z. 20–21).</summary>
    public static int Code(int mat, int tone) => 1 + mat * 8 + tone;
    public static int MatOf(int c) => c != 0 && c < 64 ? (c - 1) >> 3 : -1;
    public static int ToneOf(int c) => (c - 1) & 7;

    /// <summary>JS Math.round: rundet .5 immer nach +∞ (nicht Banker's Rounding).</summary>
    public static int Round(double x)
    {
        var f = Math.Floor(x);
        return (int)(x - f >= 0.5 ? f + 1 : f);
    }

    /// <summary>clamp (rig.js Z. 45).</summary>
    public static double Clamp(double v, double a, double b) => Math.Max(a, Math.Min(b, v));

    // rig.js Z. 25–31: Standardfarben benutzen exakt die Töne der Referenz
    private static readonly Dictionary<string, string[]> RefRamps = new()
    {
        ["#fccc8c"] = ["#fde4c0", "#fccc8c", "#f6ae74", "#e08654", "#5e2a22"],
        ["#663d31"] = ["#86493a", "#663d31", "#4c2b25", "#38211f", "#1e1317"],
        ["#3c74a4"] = ["#4a84b6", "#3c74a4", "#2d5886", "#24406c", "#18234a"],
        ["#62a6ba"] = ["#74b6c8", "#62a6ba", "#3e6a8c", "#2c4a70", "#1e2d50"],
        ["#335a86"] = ["#3f6a98", "#335a86", "#26426a", "#1c3054", "#151e3e"],
    };

    // rig.js Z. 32–37
    public static double[] HexToHsl(string hex)
    {
        var n = Convert.ToInt32(hex[1..], 16);
        double r = (n >> 16 & 255) / 255.0, g = (n >> 8 & 255) / 255.0, b = (n & 255) / 255.0;
        double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), h = 0, s = 0, l = (mx + mn) / 2;
        if (mx != mn)
        {
            var d = mx - mn;
            s = l > .5 ? d / (2 - mx - mn) : d / (mx + mn);
            h = mx == r ? (g - b) / d + (g < b ? 6 : 0) : mx == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h *= 60;
        }
        return [h, s * 100, l * 100];
    }

    // rig.js Z. 38–42
    public static int[] HslToRgb(double h, double s, double l)
    {
        s /= 100; l /= 100;
        double K(double n) => (n + h / 30) % 12;
        var a = s * Math.Min(l, 1 - l);
        int F(double n) => Round(255 * (l - a * Math.Max(-1, Math.Min(K(n) - 3, Math.Min(9 - K(n), 1)))));
        return [F(0), F(8), F(4)];
    }

    // rig.js Z. 43
    public static int[] HexRgb(string hex)
    {
        var n = Convert.ToInt32(hex[1..], 16);
        return [n >> 16 & 255, n >> 8 & 255, n & 255];
    }

    // rig.js Z. 44
    private static double Toward(double h, double t, double deg)
    {
        var d = ((t - h + 540) % 360) - 180;
        return Math.Abs(d) <= deg ? t : (h + Math.Sign(d) * deg + 360) % 360;
    }

    /// <summary>ramp (rig.js Z. 46–57) → [hell, basis, schatten, tief, kontur].</summary>
    public static int[][] Ramp(string hex)
    {
        hex = hex.ToLowerInvariant();
        if (RefRamps.TryGetValue(hex, out var refRamp)) return refRamp.Select(HexRgb).ToArray();
        var hsl = HexToHsl(hex);
        double h = hsl[0], s = hsl[1], l = hsl[2], k = l < 30 ? 0.55 : 1;
        return
        [
            HslToRgb(Toward(h, 55, 6), s * 0.92, Clamp(l + (l > 70 ? 7 : 9), 0, 96)),
            HslToRgb(h, s, l),
            HslToRgb(Toward(h, 250, 8), s * 0.9, Clamp(l - 11 * k, 4, 100)),
            HslToRgb(Toward(h, 250, 13), s * 0.82, Clamp(l - 20 * k, 3, 100)),
            HslToRgb(Toward(h, 250, 20), Clamp(s * 0.6 + 10, 12, 55), Clamp(l * 0.4, 7, 24)),
        ];
    }
}
