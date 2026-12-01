namespace CoffeeBuddy.Avatar.Rig;

/// <summary>Pose eines Frames (Objekt b in poseOf, rig.js Z. 277). Arme: [Schulter, Ellbogen, Unterarm-Verkürzung]; Beine: [Hüfte, Knie, Schuhstellung, Länge (Standard 1)].</summary>
internal sealed class Pose
{
    public double[] Far = [];
    public double[] Near = RigAnims.HangN;
    public double[] LegF = [0, 0];
    public double[] LegN = [0, 0];
    public int Bob;
    public int Jump;
    /// <summary>Ganze Figur waagerecht versetzen (Tanzen).</summary>
    public int Dx;
    /// <summary>Ganze Figur in Achteldrehungen im Uhrzeigersinn drehen (Salto).</summary>
    public int Rot;
    /// <summary>Ganze Figur waagerecht spiegeln (Wirbelsturm: halbe Drehung).</summary>
    public bool Flip;
    /// <summary>Phase des Wirbelsturms um die Figur (0 = keiner) und Dicke seiner Bänder (von 24).</summary>
    public int Tornado, Swirl;
    public int[] Head = [0, 0];
    public string Eyes = "open";
    public string Mouth = "flat";
    public string Brows = "n";
    public double ItemT;
    public int Puff;
    public bool LowArm;
    /// <summary>Richtung eines Werkzeugs (Lichtschwert, Angel); null = Standardrichtung des Gegenstands.</summary>
    public double[]? Tool;
    /// <summary>Bewegungsspur des Lichtschwerts: vorherige Richtung.</summary>
    public double[]? Trail;
    /// <summary>Angel: 0 Pose hängt, 1 fliegt, 2 im Wasser, 3 Biss, 4 Fisch fliegt, 5 Fisch hängt, 6 Fisch in der nahen Hand.</summary>
    public int Cast;
    /// <summary>Lichtschwert mit beiden Händen: die nahe Hand liegt über dem Griff.</summary>
    public bool TwoHand;
    /// <summary>Angel: Richtung des gebogenen Rutenendes (Biss); null = gerade.</summary>
    public double[]? Bend;
    /// <summary>Funkeln an Klinge bzw. Fisch (0 = keins).</summary>
    public int Sparkle;
    /// <summary>Fisch zappelt.</summary>
    public bool Wiggle;
    /// <summary>Lichtschwert summt (schmalerer Schein), Bogen glüht nach, Treffer-Funken.</summary>
    public bool Hum, Afterglow, Sparks;
    /// <summary>Angel: Größe der Wellenringe, ein Fisch springt im Teich, Zzz (1–2), Ausrufezeichen beim Biss.</summary>
    public int Ripple, Zzz;
    public bool Leap, Alert;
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

    // Benutzen-Animation der Werkzeuge (TOOL_USE in rig.js); mit Lichtschwert oder Angel gibt es nur diese. Richtungen als Pythagoras-Tripel
    private static readonly double[][] Stance = [[-16, 12], [18, 12]], Lunge = [[20, 10], [-15, 5]], Crouch = [[15.6, 41.6], [15.6, 41.6]], Tuck = [[40, 60], [30, 50]];
    private static readonly double[] ReadyF = [-43, 113, 0.9], ReadyN = [42, 22, 1.2], Cheer = [-140, -25, 1], Hip = [-60, 63, 0.7], Grab = [25, 115, 0.9];

    private static void Legs(Pose b, double[][] l) { b.LegF = l[0]; b.LegN = l[1]; }

    private static readonly Dictionary<string, Action<int, Pose>> ToolUse = new()
    {
        // Kampfhaltung (Griff auf Bauchhöhe), ausholen, Hieb mit Funken, Hocke, Drehsprung, Hieb in der Luft, Stich, Siegersprung
        ["saber"] = (i, b) =>
        {
            switch (i)
            {
                case 0: b.Far = ReadyF; b.Near = ReadyN; b.TwoHand = true; b.Tool = [-0.6, -0.8]; Legs(b, Stance); b.Head = [-1, 0]; b.Brows = "angry"; break;
                case 1: b.Far = [142, 26, 0.9]; b.Near = [-40, 20, 1]; b.Tool = [0, -1]; Legs(b, Stance); b.Head = [1, -1]; b.Jump = -1; b.Brows = "angry"; break;
                case 2: b.Far = [95, 15, 1]; b.Near = [-40, 20, 1]; b.Tool = [-0.8, 0.6]; b.Trail = [0, -1]; Legs(b, Lunge); b.Head = [-1, 0]; b.Mouth = "big"; b.Brows = "angry"; break;
                case 3: b.Far = [55, 25, 1]; b.Near = [-40, 20, 1]; b.Tool = [-0.6, 0.8]; b.Trail = [-0.8, 0.6]; b.Afterglow = true; b.Sparks = true; Legs(b, Lunge); b.Eyes = "closed"; b.Mouth = "big"; b.Brows = "angry"; break;
                case 4: b.Far = [-60, 50, 0.7]; b.Near = [22, 18, 1]; b.TwoHand = true; b.Tool = [-0.6, -0.8]; Legs(b, Crouch); b.Head = [0, 1]; b.Brows = "angry"; break;
                case 5: b.Far = [150, 10, 1]; b.Near = [-150, -10, 1]; b.Tool = [0, -1]; b.Flip = true; b.Jump = -6; Legs(b, Tuck); b.Eyes = "happy"; b.Mouth = "o"; break;
                case 6: b.Far = [100, 10, 1]; b.Near = [-60, 10, 1]; b.Tool = [-1, 0]; b.Trail = [0, -1]; b.Jump = -3; Legs(b, [[20, 40], [10, 30]]); b.Mouth = "big"; b.Brows = "angry"; break;
                case 7: b.Far = [85, 5, 0.9]; b.Near = [-40, 20, 1]; b.Tool = [-0.8, -0.6]; Legs(b, Lunge); b.Mouth = "big"; b.Brows = "angry"; b.Sparkle = 1; break;
                case 8: b.Far = [150, 15, 1]; b.Near = Cheer; b.Tool = [-0.6, -0.8]; b.Jump = -4; Legs(b, [[10, 20], [-5, 15]]); b.Eyes = "happy"; b.Mouth = "big"; b.Sparkle = 2; break;
                default: b.Far = [150, 15, 1]; b.Near = Cheer; b.Tool = [-0.6, -0.8]; Legs(b, [[6, 10], [6, 10]]); b.Bob = 1; b.Eyes = "happy"; b.Mouth = "big"; b.Sparkle = 1; break;
            }
            b.Hum = i % 2 == 1;   // die Klinge summt
        },
        // pfeifend warten, ausholen, auswerfen, dösen (Zzz, ein Fisch springt), Biss (!), gegen die gebogene Rute ziehen, Freudensprung, Fisch stolz zeigen
        ["rod"] = (i, b) =>
        {
            switch (i)
            {
                case 0: b.Far = Hold; b.Near = Hip; b.Tool = [-0.6, -0.8]; b.Cast = 0; b.Mouth = "o"; break;
                case 1: b.Far = [120, 30, 1]; b.Near = [-40, 20, 1]; b.Tool = [0, -1]; b.Cast = 0; Legs(b, Stance); b.Head = [1, 0]; b.Brows = "angry"; break;
                case 2: b.Far = [80, 30, 1]; b.Near = [-30, 10, 1]; b.Tool = [-0.8, -0.6]; b.Cast = 1; Legs(b, Lunge); b.Head = [-1, 0]; b.Mouth = "o"; b.Eyes = "happy"; break;
                case 3: b.Far = [55, 45, 1]; b.Near = Hip; b.Tool = [-0.8, -0.6]; b.Cast = 2; b.Ripple = 2; b.Eyes = "closed"; b.Bob = 1; b.Zzz = 1; break;
                case 4: b.Far = [50, 50, 1]; b.Near = Hip; b.Tool = [-0.8, -0.6]; b.Cast = 2; b.Ripple = 3; b.Eyes = "closed"; b.Bob = 2; b.Head = [0, 1]; b.Mouth = "o"; b.Zzz = 2; b.Leap = true; break;
                case 5: b.Far = [60, 40, 1]; b.Near = Grab; b.Tool = [-0.8, -0.6]; b.Bend = [-0.6, 0.8]; b.Cast = 3; b.Jump = -2; b.Alert = true; b.Mouth = "o"; b.Head = [0, -1]; break;
                case 6: b.Far = [110, 30, 1]; b.Near = Grab; b.Tool = [0, -1]; b.Bend = [-0.8, -0.6]; b.Cast = 4; Legs(b, Stance); b.Head = [1, 0]; b.Brows = "angry"; b.Mouth = "big"; break;
                case 7: b.Far = [95, 45, 1]; b.Near = Cheer; b.Tool = [-0.6, -0.8]; b.Cast = 5; b.Jump = -4; Legs(b, [[10, 20], [-5, 15]]); b.Eyes = "happy"; b.Mouth = "big"; b.Sparkle = 1; break;
                case 8: b.Far = [10, 40, 0.8]; b.Near = [-95, 10, 1]; b.Tool = [-0.6, -0.8]; b.Cast = 6; b.Head = [1, 0]; b.Eyes = "happy"; b.Mouth = "big"; b.Sparkle = 1; break;
                default: b.Far = [10, 40, 0.8]; b.Near = [-95, 10, 1]; b.Tool = [-0.6, -0.8]; b.Cast = 6; b.Wiggle = true; b.Bob = 1; b.Head = [1, 0]; b.Eyes = "happy"; b.Mouth = "big"; b.Sparkle = 2; break;
            }
        },
    };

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
            if (RigParts.Items.TryGetValue(item, out var it) && it.Food) { if (i >= 5) { b.Eyes = "happy"; b.Mouth = i % 2 != 0 ? "o" : "flat"; } }
            else if (item == "cigarette") { if (i == 6 || i == 7) { b.Mouth = "o"; b.Puff = i - 5; } }
            else if (item == "syringe") { if (seq == 1) b.Mouth = "sad"; if (i >= 6) { b.Eyes = "happy"; b.Mouth = "big"; } }
            else if (i >= 6) { b.Eyes = "happy"; b.Mouth = i == 7 || i == 8 ? "big" : "flat"; }
        }),
        new("wave", "Winken", 8, 8, (i, b, _) =>
        {
            b.Near = [-115, -50 + (i % 4 < 2 ? -18 : 16), 1]; b.Eyes = "happy"; b.Mouth = "big"; b.Bob = i % 4 == 1 ? 1 : 0;
        }),
        new("happy", "Freuen", 10, 8, (i, b, item) =>
        {
            b.Jump = new[] { 0, 0, -3, -5, -5, -3, 0, 0 }[i];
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
        new("backflip", "Salto", 12, 12, (i, b, _) =>
        {
            // Hocke, Absprung, sieben Achteldrehungen in der Luft (Rot), Landung und „Ta-da!“
            b.Rot = new[] { 0, 0, 1, 2, 3, 4, 5, 6, 7, 0, 0, 0 }[i];
            b.Jump = new[] { 0, -4, -14, -18, -20, -21, -21, -20, -18, -6, 0, 0 }[i];
            var tuck = b.Rot != 0;
            double cr = i == 0 || i == 10 ? 26 : i == 9 ? 6 : 0;
            b.LegF = tuck ? [95, 110] : [cr * 0.6, cr * 1.6]; b.LegN = tuck ? [100, 110] : [cr * 0.6, cr * 1.6];
            b.Far = i == 0 ? [-40, 20, 1] : tuck ? [70, 70, 1] : i == 10 ? [70, 20, 1] : i == 11 ? [125, 35, 1] : [165, 5, 1];
            b.Near = i == 0 ? [-40, 20, 1] : tuck ? [75, 70, 1] : i == 10 ? [70, 20, 1] : i == 11 ? [-140, -25, 1] : [170, 5, 1];
            b.ItemT = 0.001;
            b.Eyes = tuck ? "closed" : "happy"; b.Mouth = tuck ? "o" : "big";
        }),
        new("karate", "Karate", 8, 12, (i, b, _) =>
        {
            // breiter Stand mit Deckung; Fauststoß mit dem fernen, dann dem nahen Arm, danach Vorwärtstritt mit dem nahen Bein
            b.LegF = [-16, 12]; b.LegN = [18, 12]; b.Head = [-1, 0]; b.Brows = "angry";
            b.Far = i == 2 || i == 3 ? [90, 0, 1] : i == 5 || i == 6 ? [-35, 40, 1] : [45, 105, 0.9];
            b.Near = i == 5 || i == 6 ? [88, 0, 1.9] : [25, 115, 0.9];   // der nahe Arm muss am Rumpf vorbei
            if (i == 8 || i == 11) b.LegN = [85, 110];
            if (i == 9 || i == 10) { b.LegN = [86, 0, 1, 1.9]; b.LegF = [-8, 6]; }   // gestreckt, damit der Fuß vor dem Rumpf erscheint
            b.Mouth = i == 2 || i == 5 || i == 9 ? "big" : i == 3 || i == 6 || i == 10 ? "o" : "flat";
            b.ItemT = 0.001;
        }),
        new("dance", "Tanzen", 8, 8, (i, b, _) =>
        {
            // Disco: abwechselnd mit einem Arm nach oben zeigen, Hüfte wiegt hin und her, im Takt in die Knie
            var first = i < 4;
            b.Dx = new[] { 0, -1, -2, -1, 0, 1, 2, 1 }[i]; b.Bob = i % 2; b.Head = [first ? -1 : 1, 0];
            b.Near = first ? [-150, -10, 1] : [30, -95, 0.8];
            b.Far = first ? [-25, 95, 0.8] : [155, 10, 1];
            b.LegF = i % 2 == 1 && !first ? [14, 32] : [4, 2]; b.LegN = i % 2 == 1 && first ? [14, 32] : [-4, 2];
            b.ItemT = 0.001;
            b.Eyes = i % 4 == 3 ? "closed" : "happy"; b.Mouth = "big";
        }),
        new("spin", "Wirbelsturm", 12, 16, (i, b, _) =>
        {
            // Easter Egg: hochspringen, nach hinten ausholen, treten, herumdrehen, dann im Wirbelsturm kreiseln
            b.Brows = "angry";
            if (i == 0) { b.LegF = [15.6, 41.6]; b.LegN = [15.6, 41.6]; b.Far = [-40, 20, 1]; b.Near = [-40, 20, 1]; return; }
            if (i == 1) { b.Jump = -8; b.Far = [165, 5, 1]; b.Near = [170, 5, 1]; b.Mouth = "o"; return; }
            if (i == 2) { b.Jump = -10; b.Far = [-60, 10, 1]; b.Near = [-60, 10, 1]; b.Head = [1, 0]; return; }
            if (i == 3) { b.Jump = -8; b.LegN = [86, 0, 1, 1.9]; b.LegF = [-8, 6]; b.Far = [45, 105, 0.9]; b.Near = [25, 115, 0.9]; b.Mouth = "big"; return; }
            if (i == 15) { b.LegF = [-16, 12]; b.LegN = [18, 12]; b.Far = [45, 105, 0.9]; b.Near = [25, 115, 0.9]; b.Mouth = "big"; b.Tornado = 12; b.Swirl = 4; return; }
            // 4–14: Arme ausgebreitet, jedes zweite Frame gespiegelt (= halbe Drehung); der Wirbel schließt sich um die Figur und öffnet sich wieder
            b.Flip = i % 2 == 0; b.Jump = i == 4 ? -8 : -6 - i % 2; b.Far = [90, 0, 1]; b.Near = [-90, 0, 1];
            b.Tornado = i - 3; b.Swirl = i == 4 ? 8 : i == 5 ? 16 : i == 14 ? 12 : 24;
            b.Eyes = "closed"; b.ItemT = 0.001;
        }),
    ];

    public static readonly IReadOnlyDictionary<string, Anim> ById = All.ToDictionary(a => a.Id);

    /// <summary>poseOf (rig.js Z. 276–280); negative Frame-Indizes laufen rückwärts durch die Animation.</summary>
    public static Pose PoseOf(string item, string anim, int i)
    {
        if (!ById.TryGetValue(anim, out var a)) throw new ArgumentException($"Unbekannte Animation „{anim}“.", nameof(anim));
        var b = new Pose { Far = item != "none" ? HoldOf(item) : HangF };
        var k = ((i % a.N) + a.N) % a.N;
        // Mit Lichtschwert oder Angel gibt es nur deren Animation; jede andere wird auf ihre 10 Frames verteilt
        if (ToolUse.TryGetValue(item, out var tool)) tool(k * 10 / a.N, b); else a.PoseFn(k, b, item);
        return b;
    }
}
