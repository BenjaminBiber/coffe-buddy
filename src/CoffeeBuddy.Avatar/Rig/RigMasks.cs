using static CoffeeBuddy.Avatar.Rig.RigColors;

namespace CoffeeBuddy.Avatar.Rig;

/// <summary>Optionen von paint (rig.js Z. 137–138).</summary>
internal sealed record PaintOptions
{
    public int Hl { get; init; }
    public int Sh { get; init; } = 1;
    public bool Soft { get; init; }
    public bool Hair { get; init; }
    /// <summary>[x, y, r]: am Gelenk verschmilzt das Teil mit dem gleichfarbigen Nachbarn.</summary>
    public double[]? Merge { get; init; }
    public int? Stripe { get; init; }
}

/// <summary>Masken-Primitive, stamp und der Shader paint (rig.js Z. 92–169).</summary>
internal static class RigMasks
{
    public static byte[] Mk() => new byte[W * W];                                   // rig.js Z. 107
    public static bool Inb(int x, int y) => x >= 0 && y >= 0 && x < W && y < W;     // rig.js Z. 108

    // rig.js Z. 109
    public static void Set(byte[] m, double x, double y, byte v = 1)
    {
        int xi = Round(x), yi = Round(y);
        if (Inb(xi, yi)) m[yi * W + xi] = v;
    }

    // rig.js Z. 110
    public static void Rect(byte[] m, double x0, double y0, double x1, double y1, byte v = 1)
    {
        for (var y = Round(y0); y <= Round(y1); y++)
            for (var x = Round(x0); x <= Round(x1); x++)
                if (Inb(x, y)) m[y * W + x] = v;
    }

    // rig.js Z. 111 – (a) ** 2 ist in V8 (fdlibm pow) exakt a * a
    public static void Disc(byte[] m, double cx, double cy, double r, byte v = 1)
    {
        for (var y = (int)Math.Floor(cy - r); y <= Math.Ceiling(cy + r); y++)
            for (var x = (int)Math.Floor(cx - r); x <= Math.Ceiling(cx + r); x++)
                if (Inb(x, y) && Sq(x - cx) + Sq(y - cy) <= r * r) m[y * W + x] = v;
    }

    // rig.js Z. 112–120
    public static void Capsule(byte[] m, double x0, double y0, double x1, double y1, double r, byte v = 1)
    {
        double dx = x1 - x0, dy = y1 - y0, l = dx * dx + dy * dy;
        if (l == 0) l = 1;
        for (var y = (int)Math.Floor(Math.Min(y0, y1) - r); y <= Math.Ceiling(Math.Max(y0, y1) + r); y++)
            for (var x = (int)Math.Floor(Math.Min(x0, x1) - r); x <= Math.Ceiling(Math.Max(x0, x1) + r); x++)
            {
                if (!Inb(x, y)) continue;
                double t = Clamp(((x - x0) * dx + (y - y0) * dy) / l, 0, 1), qx = x0 + t * dx, qy = y0 + t * dy;
                if (Sq(x - qx) + Sq(y - qy) <= r * r) m[y * W + x] = v;
            }
    }

    // rig.js Z. 121–129
    public static void Tri(byte[] m, double ax, double ay, double bx, double by, double cx, double cy, byte v = 1)
    {
        static double Sg(double px, double py, double qx, double qy, double rx, double ry) => (px - rx) * (qy - ry) - (qx - rx) * (py - ry);
        for (var y = (int)Math.Floor(Math.Min(ay, Math.Min(by, cy))); y <= Math.Ceiling(Math.Max(ay, Math.Max(by, cy))); y++)
            for (var x = (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx))); x <= Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))); x++)
            {
                if (!Inb(x, y)) continue;
                double d1 = Sg(x, y, ax, ay, bx, by), d2 = Sg(x, y, bx, by, cx, cy), d3 = Sg(x, y, cx, cy, ax, ay);
                if (!((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0))) m[y * W + x] = v;
            }
    }

    // rig.js Z. 130 – ohne Verschiebung wird dieselbe Maske zurückgegeben
    public static byte[] Shift(byte[] m, int dx, int dy)
    {
        if (dx == 0 && dy == 0) return m;
        var o = Mk();
        for (var y = 0; y < W; y++)
            for (var x = 0; x < W; x++)
                if (m[y * W + x] != 0 && Inb(x + dx, y + dy)) o[(y + dy) * W + x + dx] = m[y * W + x];
        return o;
    }

    // rig.js Z. 131
    public static void Px(int[] t, int x, int y, int c)
    {
        if (Inb(x, y)) t[y * W + x] = c;
    }

    // rig.js Z. 92–104
    public static void Stamp(int[] t, string[] rows, int x0, int y0, IReadOnlyDictionary<char, int>? key = null, int? minRow = null, int? stripe = null)
    {
        key ??= RigParts.Ch;
        for (var r = 0; r < rows.Length; r++)
        {
            var y = y0 + r;
            if (y < 0 || y >= W || (minRow != null && r < minRow)) continue;
            var row = rows[r];
            for (var c = 0; c < row.Length; c++)
            {
                if (!key.TryGetValue(row[c], out var k) || k == 0) continue;
                var x = x0 + c;
                if (x < 0 || x >= W) continue;
                if (stripe != null && MatOf(k) == Top && ToneOf(k) != 4 && ((y - stripe.Value) % 4 + 4) % 4 < 2) k = Code(Acc, ToneOf(k));
                t[y * W + x] = k;
            }
        }
    }

    // rig.js Z. 134–135
    private static readonly (int Dx, int Dy)[] N4 = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private static double Hash(int x, int y)
    {
        var s = Math.Sin(x * 127.1 + y * 311.7) * 43758.5453;
        return s - Math.Floor(s);
    }

    /// <summary>Kontur am Rand, Schattenband unten rechts, sonst Grundton (rig.js Z. 137–169).</summary>
    public static void Paint(int[] t, byte[] m, int mat, PaintOptions? o = null)
    {
        o ??= new PaintOptions();
        int hl = o.Hl, sh = o.Sh;
        bool soft = o.Soft, hair = o.Hair;
        int Run(int x, int y, int dx, int dy)
        {
            var k = 1;
            while (k < 9 && Inb(x + dx * k, y + dy * k) && m[(y + dy * k) * W + x + dx * k] != 0) k++;
            return k;
        }
        var res = new List<int>();
        for (var y = 0; y < W; y++)
            for (var x = 0; x < W; x++)
            {
                int p = y * W + x, v = m[p];
                if (v == 0) continue;
                bool edge = false, allOver = true, allSame = true;
                foreach (var (dx, dy) in N4)
                {
                    int nx = x + dx, ny = y + dy;
                    if (!Inb(nx, ny)) { edge = true; allOver = false; allSame = false; continue; }
                    if (m[ny * W + nx] == 0)
                    {
                        edge = true;
                        if (t[ny * W + nx] == 0) allOver = false;
                        if (MatOf(t[ny * W + nx]) != mat) allSame = false;
                    }
                }
                var tone = 1;
                if (edge && o.Merge != null && allSame && Sq(x - o.Merge[0]) + Sq(y - o.Merge[1]) <= Sq(o.Merge[2])) tone = 2;
                else if (edge) tone = soft && allOver ? 3 : 4;
                else if (v == 2) tone = 3;
                else if (v == 3) tone = 0;
                else if (hair)
                {
                    // große Farbflächen von hell (oben links) nach dunkel (unten rechts), in 2x2-Blöcken gebrochen
                    var u = ((x - 40.5) * 0.55 + (y - 24) * 0.83) / 15 + (Hash(x >> 1, y >> 1) - 0.5) * 0.55;
                    tone = u < -0.3 ? 1 : u < 0.3 ? 2 : 3;
                    if (tone == 1 && Hash(x * 3, y * 7) < 0.05) tone = 0;
                    if (Math.Min(Run(x, y, 1, 0), Run(x, y, 0, 1)) - 1 <= 1 && tone < 3) tone++;
                }
                else
                {
                    int dark = Math.Min(Run(x, y, 1, 0), Run(x, y, 0, 1)) - 1, light = Math.Min(Run(x, y, -1, 0), Run(x, y, 0, -1)) - 1;
                    if (dark <= sh) tone = 2;
                    else if (hl != 0 && light <= hl) tone = 0;
                }
                var mm = mat;
                if (o.Stripe != null && tone != 4 && ((y - o.Stripe.Value) % 4 + 4) % 4 < 2) mm = Acc;
                res.Add(p);
                res.Add(Code(mm, tone));
            }
        for (var i = 0; i < res.Count; i += 2) t[res[i]] = res[i + 1];
    }

    public static double Sq(double a) => a * a;
}
