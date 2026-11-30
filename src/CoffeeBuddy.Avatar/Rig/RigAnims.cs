namespace CoffeeBuddy.Avatar.Rig;

/// <summary>Pose eines Frames (Objekt b in poseOf, rig.js Z. 277). Arme: [Schulter, Ellbogen, Unterarm-Verkürzung]; Beine: [Hüfte, Knie, Schuhstellung].</summary>
internal sealed class Pose
{
    public double[] Far = [];
    public double[] Near = RigAnims.HangN;
    public double[] LegF = [0, 0];
    public double[] LegN = [0, 0];
    public int Bob;
    public int Jump;
    public int[] Head = [0, 0];
    public string Eyes = "open";
    public string Mouth = "flat";
    public string Brows = "n";
    public double ItemT;
    public int Puff;
    public bool LowArm;
}

/// <summary>Animationen: Gelenkwinkel pro Frame (rig.js Z. 238–280).</summary>
internal static class RigAnims
{
    public static readonly double[] Hold = [8, 82, 0.75], HangF = [4, 6, 1], HangN = [-8, 5, 1], MouthPose = [95, 115, 1], Mid = [50, 100, 0.8];

    private static double[] HoldOf(string item) => RigParts.Items.TryGetValue(item, out var it) && it.Pose != null ? it.Pose : Hold;

    /// <summary>lerp (rig.js Z. 241): fehlende Werte in b gelten als 1.</summary>
    public static double[] Lerp(double[] a, double[] b, double t) => a.Select((v, i) => v + ((i < b.Length ? b[i] : 1) - v) * t).ToArray();

    public sealed record Anim(string Id, string Label, int Fps, int N, Action<int, Pose, string> PoseFn);

    private static readonly double[][] WalkFront = [[32, 0, 1], [20, 24, 0], [2, 0, 0], [-16, 4, 0]];
    private static readonly double[][] WalkBack = [[-30, 6, 2], [-26, 52, 2], [10, 78, 2], [34, 38, 1]];
    private static readonly double[] UseSeq = [0, .5, 1, 1, 1, 1, .5, 0, 0, 0];

    // rig.js Z. 242–275 – Reihenfolge wie im Konfigurator
    public static readonly Anim[] All =
    [
        new("idle", "Stehen", 5, 6, (i, b, _) => b.Bob = i >= 3 ? 1 : 0),
        new("walk", "Laufen", 10, 8, (i, b, item) =>
        {
            // vorderes Bein setzt mit der Ferse auf, hinteres stößt mit den Zehen ab
            int k = i % 4;
            var farLeads = i < 4;
            b.LegF = farLeads ? WalkFront[k] : WalkBack[k];
            b.LegN = farLeads ? WalkBack[k] : WalkFront[k];
            static double[] Swing(double a) => [-a * 0.55 - 4, 8 + Math.Max(0, -a * 0.55) * 0.9, 1];   // Arm schwingt gegen das Bein derselben Seite
            b.Near = Swing(b.LegN[0]);
            b.Far = item != "none" ? [HoldOf(item)[0] + (k == 1 ? 2 : 0), 82, HoldOf(item)[2]] : Swing(b.LegF[0]);
            b.Head = [-1, 0];
        }),
        new("use", "Benutzen", 7, 10, (i, b, item) =>
        {
            if (item == "none") { b.Bob = i % 4 >= 2 ? 1 : 0; return; }
            var seq = UseSeq[i];
            b.Far = seq == 1 ? MouthPose : seq == .5 ? Mid : HoldOf(item);
            b.ItemT = seq;
            if (seq == 1) { b.Eyes = "closed"; b.Mouth = "none"; if (i == 3 || i == 4) b.Head = [1, -1]; }
            if (item == "lunch") { if (i >= 5) { b.Eyes = "happy"; b.Mouth = i % 2 != 0 ? "o" : "flat"; } }
            else if (item == "cigarette") { if (i == 6 || i == 7) { b.Mouth = "o"; b.Puff = i - 5; } }
            else if (i >= 6) { b.Eyes = "happy"; b.Mouth = i == 7 || i == 8 ? "big" : "flat"; }
        }),
        new("wave", "Winken", 8, 8, (i, b, _) =>
        {
            b.Near = [-115, -50 + (i % 4 < 2 ? -18 : 16), 1]; b.Eyes = "happy"; b.Mouth = "big"; b.Bob = i % 4 == 1 ? 1 : 0;
        }),
        new("happy", "Freuen", 10, 8, (i, b, item) =>
        {
            b.Jump = new[] { 0, 0, -3, -6, -6, -3, 0, 0 }[i];
            double cr = new double[] { 12, 26, 0, 0, 0, 0, 26, 12 }[i];
            b.LegF = [cr * 0.6, cr * 1.6]; b.LegN = [cr * 0.6, cr * 1.6];
            var up = new[] { 0, 0, .6, 1, 1, .6, 0, 0 }[i];
            b.Far = Lerp(item != "none" ? HoldOf(item) : HangF, [125, 35, 1], up);
            b.ItemT = up != 0 ? 0.001 : 0;
            b.Near = Lerp(HangN, [-140, -25, 1], up);
            b.Eyes = "happy"; b.Mouth = "big";
        }),
        new("sad", "Enttäuscht", 4, 6, (i, b, item) =>
        {
            b.Head = [-1, 2]; b.Bob = i == 2 || i == 3 ? 2 : 1; b.Eyes = i == 3 ? "closed" : "sad"; b.Brows = "sad"; b.Mouth = "sad";
            if (item != "none") { b.Far = [5, 50, 0.6]; b.LowArm = true; }
        }),
    ];

    public static readonly IReadOnlyDictionary<string, Anim> ById = All.ToDictionary(a => a.Id);

    /// <summary>poseOf (rig.js Z. 276–280); negative Frame-Indizes laufen rückwärts durch die Animation.</summary>
    public static Pose PoseOf(string item, string anim, int i)
    {
        if (!ById.TryGetValue(anim, out var a)) throw new ArgumentException($"Unbekannte Animation „{anim}“.", nameof(anim));
        var b = new Pose { Far = item != "none" ? HoldOf(item) : HangF };
        a.PoseFn(((i % a.N) + a.N) % a.N, b, item);
        return b;
    }
}
