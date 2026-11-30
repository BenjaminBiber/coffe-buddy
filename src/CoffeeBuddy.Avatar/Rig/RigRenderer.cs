using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using CoffeeBuddy.Shared;
using static CoffeeBuddy.Avatar.Rig.RigColors;
using static CoffeeBuddy.Avatar.Rig.RigMasks;
using static CoffeeBuddy.Avatar.Rig.RigParts;

namespace CoffeeBuddy.Avatar.Rig;

/// <summary>
/// Port von Rig.renderFrame aus tools/sprite-lab/rig.js: Rezept + Animation + Frame → 80×80 RGBA,
/// Pixel für Pixel wie im Konfigurator. Zustandslos und thread-safe.
/// </summary>
public static partial class RigRenderer
{
    private static readonly AvatarColors DefaultColors = new();
    private static readonly ConcurrentDictionary<string, int[][][]> PaletteCache = new();

    /// <summary>Rendert einen Frame als 80*80*4 Bytes RGBA (transparenter Hintergrund).</summary>
    public static byte[] RenderFrame(AvatarRecipe recipe, string anim, int frame, RigRenderOptions? opts = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        opts ??= new RigRenderOptions();
        var t = DrawFrame(recipe, anim, frame, opts.Blink, opts.Info);
        var pal = Palette(recipe.Colors ?? DefaultColors);
        var data = new byte[W * W * 4];
        for (var p = 0; p < W * W; p++)   // rig.js Z. 476–480
        {
            var c = t[p];
            if (c == 0) continue;
            var rgb = c >= 64 ? FxRgb[c - 64] : pal[(c - 1) >> 3][(c - 1) & 7];
            data[p * 4] = ClampByte(rgb[0]); data[p * 4 + 1] = ClampByte(rgb[1]); data[p * 4 + 2] = ClampByte(rgb[2]); data[p * 4 + 3] = 255;
        }
        if (opts.Sticker)   // rig.js Z. 481–489
        {
            var add = new List<int>();
            for (var y = 0; y < W; y++)
                for (var x = 0; x < W; x++)
                {
                    if (t[y * W + x] != 0) continue;
                    var hit = false;
                    for (var dy = -1; dy <= 1 && !hit; dy++)
                        for (var dx = -1; dx <= 1; dx++)
                            if ((dx != 0 || dy != 0) && Inb(x + dx, y + dy) && t[(y + dy) * W + x + dx] != 0) { hit = true; break; }
                    if (hit) add.Add(y * W + x);
                }
            foreach (var p in add) { data[p * 4] = data[p * 4 + 1] = data[p * 4 + 2] = 255; data[p * 4 + 3] = 255; }
        }
        return data;
    }

    /// <summary>Uint8ClampedArray-Zuweisung: runden (half-to-even) und auf 0..255 klemmen.</summary>
    private static byte ClampByte(double v) => (byte)Math.Clamp(Math.Round(v, MidpointRounding.ToEven), 0, 255);

    // palette (rig.js Z. 471) – fehlende oder ungültige Farben fallen auf DEFAULT zurück
    private static int[][][] Palette(AvatarColors c)
    {
        string[] hex = [Pick(c.Skin, DefaultColors.Skin), Pick(c.Hair, DefaultColors.Hair), Pick(c.Top, DefaultColors.Top),
            Pick(c.Pants, DefaultColors.Pants), Pick(c.Shoes, DefaultColors.Shoes), Pick(c.Accent, DefaultColors.Accent)];
        return PaletteCache.GetOrAdd(string.Join(",", hex), _ => hex.Select(Ramp).ToArray());
    }

    private static string Pick(string? value, string fallback) => !string.IsNullOrEmpty(value) && HexColor().IsMatch(value) ? value : fallback;

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();

    /// <summary>drawFrame (rig.js Z. 305–468): Materialcodes pro Pixel.</summary>
    internal static int[] DrawFrame(AvatarRecipe recipe, string anim, int i, bool blink, RigRenderInfo? info)
    {
        string item = recipe.Item ?? "none", hairStyle = recipe.Hair ?? "", top = recipe.Top ?? "", pants = recipe.Pants ?? "";
        var t = new int[W * W];
        var P = RigAnims.PoseOf(item, anim, i);
        var lf0 = Limb(HipF, P.LegF[0], -P.LegF[1], TH, SN);
        var ln0 = Limb(HipN, P.LegN[0], -P.LegN[1], TH, SN);
        int by = Round(68 - Math.Max(lf0[1][1], ln0[1][1] - 2)) + P.Jump, uy = by + P.Bob;   // der tiefere Fuß steht, daraus entsteht das Wippen
        int hx = P.Head[0], hy = uy + P.Head[1];
        var hair = GetHairMasks(hairStyle);
        int? stripe = top == "striped" ? uy + 41 : null;
        var hat = recipe.Hat != null && HatClip.ContainsKey(recipe.Hat) ? recipe.Hat : "none";
        var clipY = HatClip[hat];

        // 1) Haare hinten, Kapuze (rig.js Z. 313–315)
        if (hair.Back != null) Paint(t, Shift(hair.Back, hx, hy), Hair, new PaintOptions { Hair = true });
        if (top == "hoodie") { var m = Mk(); Disc(m, 52.5, 42 + uy, 4.6); Paint(t, m, Top, new PaintOptions { Sh = 2 }); }

        // 2) Beine und Schuhe, ferner Fuß steht 2 Pixel höher (rig.js Z. 317–328)
        void Leg(double[] hip, double[] ang, bool near)
        {
            double[] h = [hip[0], hip[1] + by];
            var l = Limb(h, ang[0], -ang[1], TH, SN);
            double[] knee = l[0], ank = l[1];
            if (pants == "shorts") { var s = Mk(); Capsule(s, knee[0], knee[1], ank[0], ank[1], 2.8); Paint(t, s, Skin); }
            var m = Mk(); Capsule(m, h[0], h[1], knee[0], knee[1], LegR);
            if (pants != "shorts") Capsule(m, knee[0], knee[1], ank[0], ank[1], LegR);
            if (near) Rect(m, 35, 57 + by, 49, 61 + by);
            Paint(t, m, Pants);
            for (var y = 57 + by; y <= 59 + by; y++)
                for (var x = 30; x < 56; x++)
                {
                    var p = y * W + x;
                    if (MatOf(t[p]) == Pants && ToneOf(t[p]) == 1) t[p] = Code(Pants, 2);
                }
            var shoe = ang.Length > 2 ? (int)ang[2] : 0;   // ang[2] | 0
            Stamp(t, ShoePoses[shoe], Round(ank[0]) - 7, Math.Min(Round(ank[1]), (near ? 70 : 68) + P.Jump) + 1);
        }
        Leg(HipF, P.LegF, false); Leg(HipN, P.LegN, true);

        // 3) Rumpf: Pixel aus der Referenz, Varianten ändern nur Details (rig.js Z. 331–335)
        Stamp(t, RefTorso, OX + 15, OY + 28 + uy, stripe: stripe);
        void Tp(int x, int y, int c) => Px(t, x, y + uy, c);
        if (top == "hoodie")
        {
            for (var x = 38; x <= 45; x++) Tp(x, 51, Code(Top, 2));
            foreach (var x in new[] { 39, 43 }) for (var y = 43; y <= 47; y++) Tp(x, y, Fx("cord"));
        }
        if (top == "shirt")
        {
            for (var y = 44; y <= 55; y++) Tp(41, y, Code(Top, 2));
            foreach (var (x, y) in new[] { (36, 41), (37, 41), (38, 41), (37, 42), (38, 42), (44, 41), (45, 41), (44, 42) }) Tp(x, y, Code(Top, 0));
        }
        if (top == "cardigan") for (var y = 43; y <= 56; y++) for (var x = 38; x <= 43; x++) Tp(x, y, Code(Acc, x == 38 || x == 43 ? 2 : 1));

        // 4) Kopf: berechneter Schädel, darüber das Gesicht aus der Referenz (rig.js Z. 338–356)
        var skull = Mk();
        for (var y = 12; y < 44; y++) for (var x = 24; x < 56; x++) if (InSkull(x, y)) skull[y * W + x] = 1;
        var head = Shift(skull, hx, hy);
        var before = (int[])t.Clone();
        Paint(t, head, Skin, new PaintOptions { Sh = 2 });
        for (var y = Math.Max(0, 27 + hy); y < W; y++)   // links vom Referenz-Gesicht und unter dem Kinn gilt nur die Referenz
        {
            var ri = y - 27 - hy;
            var first = ri < RefFace.Length ? FirstNonDot(RefFace[ri]) : 99;
            for (var x = 0; x < W; x++) if (head[y * W + x] != 0 && x < OX + 9 + hx + first) t[y * W + x] = before[y * W + x];
        }
        Stamp(t, RefFace, OX + 9 + hx, OY + 16 + hy);
        var beard = recipe.Beard ?? "";
        if (beard == "stubble")
        {
            for (var y = 34; y <= 39; y++)
                for (var x = 30; x <= 46; x++)
                {
                    var p = (y + hy) * W + x + hx;
                    if ((x + y) % 2 == 0 && MatOf(t[p]) == Skin && ToneOf(t[p]) < 3) t[p] = Code(Hair, 1);
                }
        }
        else if (beard != "none")
        {
            var m = Mk();
            bool Face(int x, int y) { var c = t[(y + hy) * W + x + hx]; return MatOf(c) == Skin || c == Fx("mouth"); }
            if (beard == "full") for (var y = 33; y <= 40; y++) for (var x = 28; x <= 47; x++) if (Face(x, y) && (y >= 37 || x >= 44 || x <= 31)) m[y * W + x] = 1;
            if (beard == "goatee") for (var y = 37; y <= 40; y++) for (var x = 33; x <= 41; x++) if (Face(x, y)) m[y * W + x] = 1;
            Rect(m, 34, 34, 40, 34); Rect(m, 33, 35, 35, 35); Rect(m, 39, 35, 41, 35);
            Paint(t, Shift(m, hx, hy), Hair, new PaintOptions { Hair = true, Soft = true });
            if (P.Mouth == "flat") Stamp(t, ["mmm"], 36 + hx, 36 + hy);
        }
        Expression(t, hx, hy, P, blink);

        // 5) Haare, Ohr, Kopfbedeckung (rig.js Z. 359–404)
        if (hair.Ref) Stamp(t, RefHair, OX + hx, OY + hy, minRow: clipY != 0 ? clipY - OY : 0);
        else
        {
            var hf = hair.Front;
            if (clipY != 0) { hf = (byte[])hf.Clone(); Array.Clear(hf, 0, clipY * W); }
            Paint(t, Shift(hf, hx, hy), Hair, new PaintOptions { Hair = true, Soft = true });
        }
        for (var y = 2; y < W; y++)   // Schlagschatten der Haare auf der Stirn
            for (var x = 0; x < W; x++)
            {
                var p = y * W + x;
                if (y - hy < 27 && head[p] != 0 && MatOf(t[p]) == Skin && ToneOf(t[p]) < 2 && (MatOf(t[p - W]) == Hair || MatOf(t[p - 2 * W]) == Hair)) t[p] = Code(Skin, 2);
            }
        if (hair.Ear || (clipY != 0 && hair.Back == null && hairStyle != "bob" && hairStyle != "afro")) Stamp(t, RefEar, OX + 28 + hx, OY + 19 + hy);
        if (hat != "none" && hat != "headphones") DrawHat(t, hat, hx, hy);
        if (hat == "headphones")
        {
            var m = Mk();
            for (var y = 10; y <= 32; y++)
                for (var x = 42; x < 58; x++)
                {
                    var d = Sq((x - 42) / 8.5) + Sq((y - 32) / 19.0);
                    if (d <= 1.12 && d >= 0.74) m[y * W + x] = 1;
                }
            Paint(t, Shift(m, hx, hy), Acc, new PaintOptions { Sh = 0, Soft = true });
            var c = Mk(); Disc(c, 50.5 + hx, 33 + hy, 4.2); Paint(t, c, Acc, new PaintOptions { Hl = 1 });
        }

        // 6) Gesichts-Extras und Brille (rig.js Z. 407–426)
        var extra = string.IsNullOrEmpty(recipe.Extra) ? "none" : recipe.Extra;
        void Fp(int x, int y, int c) => Px(t, x + hx, y + hy, c);
        if (extra == "freckles") foreach (var (x, y) in new[] { (30, 34), (32, 33), (34, 34), (40, 34), (42, 33), (44, 34) }) { if (MatOf(t[(y + hy) * W + x + hx]) == Skin) Fp(x, y, Code(Skin, 3)); }
        if (extra == "blush") foreach (var (x, y) in new[] { (30, 34), (31, 34), (42, 34), (43, 34), (44, 34) }) { if (MatOf(t[(y + hy) * W + x + hx]) == Skin) Fp(x, y, Fx("blush")); }
        if (extra == "earring" && hair.Ear) { Fp(50, 36, Fx("gold")); Fp(50, 37, Fx("gold")); Fp(51, 37, Fx("gold")); }
        if (extra == "plaster") { for (var x = 41; x <= 44; x++) { Fp(x, 33, Fx("cord")); Fp(x, 34, Fx("mug2")); } Fp(42, 33, Fx("mug2")); }
        var g = recipe.Glasses ?? "";
        if (g != "none")
        {
            var dark = g == "sun" || g == "patch";
            var f = Fx(dark ? "sun" : "frame");
            foreach (var ex in g == "monocle" ? [39] : g == "patch" ? [32] : new[] { 32, 39 })
            {
                int x0 = ex - 2, x1 = ex + 3, y0 = 29, y1 = 34;
                for (var y = y0; y <= y1; y++)
                    for (var x = x0; x <= x1; x++)
                    {
                        bool border = x == x0 || x == x1 || y == y0 || y == y1, corner = (x == x0 || x == x1) && (y == y0 || y == y1);
                        if (g != "square" && corner) continue;
                        if (border || dark) Fp(x, y, f);
                    }
                if (g == "sun") { Fp(ex - 1, 30, Fx("sunHi")); Fp(ex, 30, Fx("sunHi")); Fp(ex - 1, 31, Fx("sunHi")); }
            }
            if (g == "monocle") foreach (var (x, y) in new[] { (42, 35), (43, 36), (43, 37), (44, 38), (44, 39) }) Fp(x, y, Fx("gold"));
            else if (g == "patch") { for (var k = 0; k <= 10; k++) Fp(36 + k, 29 - Round(k * 0.45), f); Fp(29, 29, f); }
            else { Fp(36, 31, f); for (var x = 43; x <= 48; x++) Fp(x, 31, f); }
        }

        // 6b) Hals: Schal, Krawatte, Fliege, Ausweis (rig.js Z. 429–446)
        DrawNeck(t, string.IsNullOrEmpty(recipe.Neck) ? "none" : recipe.Neck, uy);

        // 7) Arme: naher Arm, dann ferner Arm mit Hand und Gegenstand (rig.js Z. 449–466)
        if (info != null) info.Item = null;
        void Arm(double[] sh, double[] ang, bool withItem)
        {
            double[] s = [sh[0], sh[1] + uy];
            var l = Limb(s, ang[0], ang[1], UA, FA * (ang.Length > 2 ? ang[2] : 1));
            double[] el = l[0], wr = l[1], d2 = l[2];
            double[] hand = [wr[0] + d2[0] * 2.5, wr[1] + d2[1] * 2.5];
            int hxr = Round(hand[0]), hyr = Round(hand[1]);
            if (top == "tshirt")
            {
                var sk = Mk(); Capsule(sk, s[0], s[1], el[0], el[1], 2.7); Capsule(sk, el[0], el[1], wr[0], wr[1], 2.7); Paint(t, sk, Skin);
                var d1 = Dir(ang[0]);
                var m = Mk(); Capsule(m, s[0], s[1], s[0] + d1[0] * 3.4, s[1] + d1[1] * 3.4, ArmR + 0.2); Paint(t, m, Top, new PaintOptions { Merge = [s[0], s[1], 5.5] });
            }
            else
            {
                var m = Mk(); Capsule(m, s[0], s[1], el[0], el[1], ArmR); Capsule(m, el[0], el[1], wr[0], wr[1], ArmR);
                Paint(t, m, Top, new PaintOptions { Stripe = stripe, Merge = [s[0], s[1], 5.5] });
            }
            var it = withItem && item != "none" ? Items.GetValueOrDefault(item) : null;
            if (!(it != null && it.HideHand && P.ItemT == 0 && !P.LowArm)) Stamp(t, RefHand, hxr - 4, hyr - 3);
            if (it != null)
            {
                var off = RigAnims.Lerp(it.Hold, it.Mouth, P.ItemT);
                int ox = hxr + Round(off[0]), oy = hyr + Round(off[1]);
                Stamp(t, it.Grid, ox, oy, it.Key);
                if (info != null) info.Item = new RigItemInfo(ox, oy, it.Grid[0].Length, it.Grid.Length, P.ItemT == 1);
            }
        }
        Arm(ShN, P.Near, false);
        Arm(ShF, P.Far, true);
        if (info != null) { info.Mouth = (36 + hx, 36 + hy); info.Puff = P.Puff; }
        return t;
    }

    private static int FirstNonDot(string row)
    {
        var i = 0;
        while (i < row.Length && row[i] == '.') i++;
        return i < row.Length ? i : -1;   // row.search(/[^.]/)
    }

    // Gesichtsausdruck: ändert nur Augen, Brauen, Mund des Referenz-Gesichts (rig.js Z. 283–302)
    private static void Expression(int[] t, int hx, int hy, Pose P, bool blink)
    {
        int e = Fx("eye"), mo = Fx("mouth"), s = Code(Skin, 1), b = Code(Hair, 4);
        void Pp(int x, int y, int c) => Px(t, x + hx, y + hy, c);
        var eyes = blink && P.Eyes == "open" ? "closed" : P.Eyes;
        if (eyes != "open")
            foreach (var ex in new[] { 32, 39 })
            {
                for (var y = 30; y <= 32; y++) { Pp(ex, y, s); Pp(ex + 1, y, s); }
                if (eyes == "closed") for (var x = ex - 1; x <= ex + 2; x++) Pp(x, 32, e);
                else if (eyes == "happy") { Pp(ex - 1, 32, e); Pp(ex, 31, e); Pp(ex + 1, 31, e); Pp(ex + 2, 32, e); }
                else if (eyes == "sad") { Pp(ex, 31, e); Pp(ex + 1, 31, e); Pp(ex, 32, e); Pp(ex + 1, 32, e); }
            }
        if (P.Brows == "sad")
        {
            for (var x = 30; x <= 33; x++) { Pp(x, 27, x >= 31 ? s : Code(Skin, 4)); Pp(x, 28, s); }
            for (var x = 39; x <= 41; x++) { Pp(x, 27, s); Pp(x, 28, s); }
            Pp(30, 29, b); Pp(31, 28, b); Pp(32, 28, b); Pp(33, 27, b); Pp(39, 27, b); Pp(40, 28, b); Pp(41, 28, b); Pp(42, 29, b);
        }
        var m = P.Mouth;
        if (m != "flat")
        {
            for (var x = 36; x <= 38; x++) Pp(x, 36, s);
            if (m == "big") { for (var x = 35; x <= 39; x++) Pp(x, 35, mo); Pp(36, 36, mo); Pp(37, 36, Fx("tongue")); Pp(38, 36, mo); }
            else if (m == "sad") { Pp(35, 37, mo); Pp(36, 36, mo); Pp(37, 36, mo); Pp(38, 36, mo); Pp(39, 37, mo); }
            else if (m == "o") { Pp(36, 35, mo); Pp(37, 35, mo); Pp(36, 36, mo); Pp(37, 36, mo); }
        }
    }

    // Kopfbedeckungen außer Kopfhörern (rig.js Z. 368–398)
    private static void DrawHat(int[] t, string hat, int hx, int hy)
    {
        var m = Mk();
        void Hp(int x, int y, int c) => Px(t, x + hx, y + hy, c);
        var o = new PaintOptions { Hl = 2, Sh = 2, Soft = true };
        Action? post = null;
        void Dome(double g, int lim) { for (var y = 6; y <= lim; y++) for (var x = 20; x < 62; x++) if (InSkull(x, y, g)) m[y * W + x] = 1; }
        switch (hat)
        {
            case "beanie": case "pompom":
                Dome(3.2, 25);
                for (var y = 23; y <= 25; y++) for (var x = 20; x < 62; x++) if (m[y * W + x] != 0 && (x % 2 == 0 || y == 23)) m[y * W + x] = 2;
                if (hat == "pompom") Disc(m, 41, 11.5, 3.4);
                break;
            case "cap": Dome(2.6, 24); Capsule(m, 21, 24, 31, 24, 1.5); break;
            case "tophat": Rect(m, 31, 8, 50, 20); Capsule(m, 25, 21, 56, 21, 1.6); Rect(m, 32, 17, 49, 18, 2); break;
            case "cowboy":
                Rect(m, 33, 12, 48, 20); Rect(m, 32, 14, 49, 20); m[12 * W + 40] = 0; m[12 * W + 41] = 0;
                Capsule(m, 23, 21, 58, 21, 1.7); Disc(m, 23, 19.6, 1.6); Disc(m, 58, 19.6, 1.6); Rect(m, 33, 18, 48, 19, 2);
                break;
            case "crown":
                Rect(m, 31, 15, 50, 21);
                foreach (var cx in new[] { 32.5, 38, 43, 48.5 }) Tri(m, cx - 2.6, 15, cx + 2.6, 15, cx, 9);
                post = () =>
                {
                    Hp(35, 18, Fx("gemR")); Hp(36, 18, Fx("gemR")); Hp(40, 18, Fx("gemB")); Hp(41, 18, Fx("gemB")); Hp(45, 18, Fx("gemR")); Hp(46, 18, Fx("gemR"));
                };
                break;
            case "chef": Rect(m, 32, 15, 49, 22); Disc(m, 34, 13, 4.5); Disc(m, 41, 11.5, 5); Disc(m, 48, 13, 4.5); Rect(m, 33, 19, 48, 19, 2); break;
            case "party":
                Tri(m, 31, 22, 51, 22, 43, 9);
                for (var y = 9; y <= 22; y++) for (var x = 30; x < 52; x++) if (m[y * W + x] != 0 && (x + y) % 5 == 0) m[y * W + x] = 2;
                post = () =>
                {
                    for (var y = -2; y <= 2; y++)
                        for (var x = -2; x <= 2; x++)
                            if (x * x + y * y <= 5) Hp(43 + x, 8 + y, Fx(x * x + y * y > 2 ? "mug3" : x + y < 0 ? "white" : "mug2"));
                };
                break;
            case "headband":
                for (var y = 21; y <= 24; y++) for (var x = 20; x < 62; x++) if (InSkull(x, y, 2.6)) m[y * W + x] = 1;
                o = new PaintOptions { Sh = 1, Soft = true };
                break;
            case "bow": Tri(m, 48, 15, 42, 10.5, 42, 19.5); Tri(m, 48, 15, 54, 10.5, 54, 19.5); Disc(m, 48, 15, 1.7); o = new PaintOptions { Sh = 1, Soft = true }; break;
            case "santa":
                Dome(3.2, 22); Capsule(m, 47, 12, 56, 19, 3);
                post = () =>
                {
                    for (var y = 22; y <= 25; y++)
                        for (var x = 20; x < 62; x++)
                            if (InSkull(x, y, 3.6)) Hp(x, y, Fx(!InSkull(x - 1, y, 3.6) || !InSkull(x + 1, y, 3.6) || y == 25 ? "mug3" : y == 22 ? "white" : "mug1"));
                    for (var y = -3; y <= 3; y++)
                        for (var x = -3; x <= 3; x++)
                            if (x * x + y * y <= 8) Hp(58 + x, 22 + y, Fx(x * x + y * y > 4 ? "mug3" : x + y > 1 ? "mug2" : "white"));
                };
                break;
        }
        Paint(t, Shift(m, hx, hy), Acc, o);
        post?.Invoke();
    }

    // Hals: Schal, Krawatte, Fliege, Ausweis, Kette (rig.js Z. 429–446)
    private static void DrawNeck(int[] t, string neck, int uy)
    {
        void Np(int x, int y, int c) => Px(t, x, y + uy, c);
        if (neck == "scarf")
        {
            var m = Mk(); Rect(m, 35, 39 + uy, 47, 42 + uy);
            foreach (var (x, y) in new[] { (35, 39), (47, 39), (35, 42), (47, 42) }) m[(y + uy) * W + x] = 0;
            Rect(m, 43, 43 + uy, 46, 50 + uy);
            for (var x = 36; x <= 46; x += 3) m[(41 + uy) * W + x] = 2;
            Paint(t, m, Acc, new PaintOptions { Sh = 1 }); Np(43, 51, Code(Acc, 4)); Np(45, 51, Code(Acc, 4));
        }
        else if (neck == "tie")
        {
            var m = Mk(); Rect(m, 40, 42 + uy, 42, 49 + uy); Rect(m, 39, 46 + uy, 43, 49 + uy); Rect(m, 40, 50 + uy, 42, 50 + uy); Set(m, 41, 51 + uy);
            for (var x = 40; x <= 42; x++) m[(44 + uy) * W + x] = 2;
            Paint(t, m, Acc, new PaintOptions { Sh = 1 });
        }
        else if (neck == "bowtie")
        {
            var m = Mk(); Tri(m, 36, 40 + uy, 36, 44 + uy, 41, 42 + uy); Tri(m, 46, 40 + uy, 46, 44 + uy, 41, 42 + uy); Disc(m, 41, 42 + uy, 1.3);
            Paint(t, m, Acc, new PaintOptions { Sh = 1 });
        }
        else if (neck == "badge")
        {
            for (var i = 0; i <= 8; i++) { Np(37 + Round(i * 0.5), 41 + i, Fx("cord")); Np(45 - Round(i * 0.5), 41 + i, Fx("cord")); }
            for (var y = 50; y <= 55; y++)
                for (var x = 39; x <= 43; x++)
                    Np(x, y, x == 39 || x == 43 || y == 50 || y == 55 ? Fx("frame") : y == 51 ? Code(Acc, 1) : Fx("white"));
            Np(41, 53, Fx("mug3"));
        }
        else if (neck == "necklace")
        {
            foreach (var (x, y) in new[] { (38, 42), (39, 43), (40, 44), (41, 44), (42, 44), (43, 43), (44, 42) }) Np(x, y, Fx("gold"));
            Np(41, 45, Fx("gemB"));
        }
    }
}
