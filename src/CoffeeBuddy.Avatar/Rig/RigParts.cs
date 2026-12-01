using System.Collections.Concurrent;
using static CoffeeBuddy.Avatar.Rig.RigColors;
using static CoffeeBuddy.Avatar.Rig.RigMasks;

namespace CoffeeBuddy.Avatar.Rig;

/// <summary>Gegenstand in der Hand (rig.js Z. 227–236).</summary>
/// <remarks>Food: wird beim Benutzen gegessen statt getrunken. Tool: wird entlang Dir gezeichnet statt gestempelt (RigRenderer.DrawTool).</remarks>
internal sealed record RigItem(string Id, double[] Hold, double[] Mouth, string[] Grid, IReadOnlyDictionary<char, int> Key, double[]? Pose = null, bool HideHand = false, bool Food = false,
    bool Tool = false, double[]? Dir = null);

/// <summary>Haarmasken einer Frisur (rig.js Z. 213).</summary>
internal sealed record HairMasks(byte[] Front, byte[]? Back, bool Ear, string[]? Grid, bool Drape = false);

/// <summary>Pixelraster aus der Referenz, Geometrie, Frisuren, Kopfbedeckungen und Gegenstände (rig.js Z. 59–236).</summary>
internal static class RigParts
{
    // ---------- Pixelraster aus der Referenz (Ursprung der Referenz liegt bei x=20, y=11), rig.js Z. 60–91 ----------
    public const int OX = 20, OY = 11;

    public static readonly IReadOnlyDictionary<char, int> Ch = new Dictionary<char, int>
    {
        ['a'] = Code(Skin, 0), ['b'] = Code(Skin, 1), ['c'] = Code(Skin, 2), ['d'] = Code(Skin, 3), ['D'] = Code(Skin, 4),
        ['1'] = Code(Hair, 0), ['2'] = Code(Hair, 1), ['3'] = Code(Hair, 2), ['4'] = Code(Hair, 3), ['5'] = Code(Hair, 4), ['H'] = Code(Hair, 4), ['h'] = Code(Hair, 0),
        ['T'] = Code(Top, 0), ['U'] = Code(Top, 1), ['V'] = Code(Top, 2), ['X'] = Code(Top, 4), ['P'] = Code(Pants, 1), ['Q'] = Code(Pants, 2), ['R'] = Code(Pants, 4),
        ['F'] = Code(Shoes, 1), ['G'] = Code(Shoes, 4), ['e'] = Fx("eye"), ['m'] = Fx("mouth"), ['u'] = Fx("mug1"), ['v'] = Fx("mug2"), ['x'] = Fx("mug3"), ['y'] = Fx("mugO"), ['k'] = Fx("coffee"),
    };

    public static readonly string[] RefHair =   // Zeile 0..23, Spalte 0..34
    [
        ".........................55........", ".............5555555555..535.......", ".............5222233344555325......",
        "..............542333333445425......", "..........5555322333344334425555...", ".........54422222333333334455445...",
        "........5422222223333334444443335..", "......5522222222234333333345444445.", "......4222422212244343333444444455.",
        ".......54422212344323333444334445..", "........52222234423233454433444445.", ".......532433344444224554434444445.",
        "......53344344551422451544444444435", "......544454455..4344...54444444435", ".......5551555...554....54444444445",
        ".........5.......5.......5545444445", ".........................555455445.", "..........................54455545.",
        "..........................55555555.", "..........................555...55.", "..........................55....5..",
        "................................5..", "...............................45..", "...............................5...",
    ];

    public static readonly string[] RefFace =   // ab Referenz-Zeile 16, Spalte 9
    [
        "DdHHHbbbbbHHHbbb...", "Dhhhhdbbbbhhhdbbd..", ".Dbbbbbbbbbbbbbbb..", ".Dbeebbbbbeebbbbc..", ".Dbeebbbbbeebbbbc..",
        ".Dbeebcbbbeebbbbcdc", ".Dbbbdbbbbbbbbbbcdd", ".Dbbbdbbbbbbbbbccdd", ".DbbbbdbbbbbbbbcddD", ".DdbbbbmmmbbbbccdD.",
        "..DdbbbbbbbbbccdD..", "...DdbbbbbbccddD...", "....DDdddddddddd...",
    ];

    public static readonly string[] RefEar = ["DdbdD", "dddcD", "ddccD", "ddcD.", "cccD.", "DDD.."];   // ab Zeile 19, Spalte 28

    public static readonly string[] RefTorso =   // ab Zeile 28, Spalte 15
    [
        "..........XXX.", "DDDDDDddddXXV.", "XVVXdddddXVVV.", "XUVXcccdXVUUU.", "XUUVXXXVUUUUU.", "XUUUUUUUUUUUV.", "XUUUUUUUUUUUV.",
        "XUUUUUUUUUUVX.", "XUUUUUUUUUUVX.", "XUUUUUUUUUUVX.", "XUUUUUUUUUVVX.", "XUUUUUUUUUUVX.", "XUUUUUUUUUUVX.", "XUUUUUUUUUVVVX",
        "XVUUUUUUUVVXVX", "XVVUUUUVVVVVVX", "XVVVUUUUUUUVVX", "XUVVVVVUUUVVVX",
    ];

    public static readonly string[] RefHand = [".DbcccDD", "DcabbbdD", "DcdbbbdD", "DdDcbcDD", ".DDccDD.", "..DDDD.."];
    public static readonly string[] RefShoe = [".....GFFFFG.", "..GGGFFFFFG.", ".GFFFFFFFFG.", "GFFFFFFFFFFG", "GFFFFFFFFFFG", "GGGGGGGGGGGG"];
    public static readonly string[] ShoeHeel = ["......GFFFG.", ".GGGGFFFFFG.", "GFFFFFFFFFG.", "GFFFFFFFFFFG", ".GGFFFFFFFFG", "...GGGGGGGGG"];   // Spitze angehoben
    public static readonly string[] ShoeToe = [".......GFFG.", "....GGGFFFFG", "..GGFFFFFFFG", ".GFFFFFFFFFG", "GFFFFFFFFGG.", "GGGGGGGGG..."];    // Ferse angehoben
    public static readonly string[][] ShoePoses = [RefShoe, ShoeHeel, ShoeToe];
    public static readonly string[] RefMug = ["...yyyyyyy.", "..yxvuuuuxy", "..yxkkkkkxy", ".yyuuuuuuxy", "yuyuuuuuuxy", "yuyuuuuuuxy", "yuyuuuuuuxy", "yuyuuuuuuxy", ".yyuuuuuuxy", "..yuuuuuuxy", "..yxuuuuvxy", "...yyyyyyy."];

    // ---------- Geometrie (Blick nach links, 3/4-Ansicht), rig.js Z. 172–177 ----------
    public static readonly double[] HC = [40.5, 27.5];

    public static bool InSkull(double x, double y, double g = 0) =>
        Math.Pow(Math.Abs((x - HC[0]) / (11 + g)), 2.6) + Math.Pow(Math.Abs((y - HC[1]) / (12 + g)), 2.6) <= 1;

    public static readonly double[] ShF = [33.8, 44], ShN = [49.3, 43.3], HipF = [38.5, 58], HipN = [45.5, 60];
    public const double UA = 7.5, FA = 7, TH = 5, SN = 5, ArmR = 3.2, LegR = 3.7;

    private static double Rad(double d) => d * Math.PI / 180;

    /// <summary>0° = unten, 90° = nach vorn (links).</summary>
    public static double[] Dir(double a) => [-Math.Sin(Rad(a)), Math.Cos(Rad(a))];

    /// <summary>limb (rig.js Z. 177) → [Gelenk, Ende, Richtung des zweiten Glieds].</summary>
    public static double[][] Limb(double[] o, double a1, double a2, double l1, double l2)
    {
        var d1 = Dir(a1);
        double[] j = [o[0] + d1[0] * l1, o[1] + d1[1] * l1];
        var d2 = Dir(a1 + a2);
        return [j, [j[0] + d2[0] * l2, j[1] + d2[1] * l2], d2];
    }

    // ---------- Frisuren, rig.js Z. 185–214 ----------
    private static void Cap(byte[] m, double g, Func<int, double> fringe, Func<int, double> nape, double backX = 45)
    {
        for (var y = 4; y < 54; y++)
            for (var x = 18; x < 66; x++)
                if (InSkull(x, y, g) && (x <= backX ? y <= fringe(x) : y <= nape(x))) m[y * W + x] = 1;
    }

    // Lange Frisuren als Pixelraster wie RefHair (Ursprung OX/OY), enthalten ihren Stirnschatten selbst (Hauttöne a–D);
    // K, L, M = Haargummi in Akzentfarbe (hell, Basis, Kontur). Ab DrapeRow (Brusthöhe) liegen sie auch über den Armen. HAIR_GRIDS in rig.js
    public const int DrapeRow = 29;
    public static readonly IReadOnlyDictionary<char, int> HairKey = new Dictionary<char, int>(Ch) { ['K'] = Code(Acc, 0), ['L'] = Code(Acc, 1), ['M'] = Code(Acc, 4) };

    private static readonly Dictionary<string, string[]> HairGrids = new()
    {
        ["long"] =   // Lang: Mittelscheitel, vorn bis über die Schulter
        [
            "",
            "",
            "",
            "...............555555555",
            ".............5524432334255",
            "...........55332443323334255",
            "..........5223314422111134245",
            ".........522311144232111224245",
            "........52221112443332331222245",
            ".......5122111224433323332222445",
            ".......512211344cc44322333222245",
            ".......5221114cc..cc422333221245",
            ".......522114c......c42333322245",
            ".......52213c........c443332224355",
            "......51223c..........cc4322224345",
            "......51224.............c434424345",
            "......51224..............4344243445",
            "......51224..............4344244445",
            "......52224..............4344444445",
            "......52234..............434..c..45",
            "......52334..............434.....45",
            "......52334..............434.....445",
            "......52334..............434....4445",
            "......52334..............434....4445",
            "......52334..............434...44445",
            "......52334..............434.4444445",
            "......52334..............434c4444445",
            "......52335..............44444444445",
            "......523325................44444445",
            "......5233235...............44444445",
            "......52332335..................4445",
            "......52333334...................445",
            "......52333344...................445",
            ".......5333444...................445",
            ".......5333444...................445",
            ".......5333444...................445",
            "........543444....................45",
            "........543444....................45",
            "........543444....................45",
            ".........53444....................45",
            ".........5344.....................45",
            "..........54......................45",
            "..................................5",
            "..................................5",
        ],
        ["wavy"] =   // Wellen: viel Volumen, gewellt bis zur Brust
        [
            "",
            "",
            "..................555",
            ".............5555533355555",
            "...........55223442333433355",
            ".........552222344111334333355",
            "........51122222441111222333335",
            ".......5212211224422332222233335",
            "......521121112344223333222233335",
            "......521211123244223333342223335",
            ".....52212112234cc4233333432233335",
            ".....5211111224c..c423333442223335",
            ".....521111144c....c44333442223333555",
            ".....5211113cc......cc433432223333445",
            ".....531213c..........c43432223333445",
            ".....531224............c4433333444445",
            "......52224.............c434444444445",
            ".....522334..............44444444445",
            ".....532334..............44444444445",
            ".....532224..............444..c..45",
            "....5333224..............444.....45",
            "....5333114..............444.....45",
            "....5222114..............444....4445",
            "....5222114..............434....4445",
            "....5222114..............434...444445",
            "....5222114..............434.44444445",
            "....5222124..............444c44444445",
            ".....5311224.............444444444445",
            ".....53222234...............444444445",
            ".....522333335..............444444445",
            "......523333345.................44445",
            "......533333444..................4445",
            ".....5333444444..................445",
            ".....5433444444..................445",
            ".....5433334444..................45",
            "....5444333334...................45",
            "....5444223334....................5",
            "....5333223334....................45",
            "....5333223334....................45",
            "....5333223334....................45",
            "....5333223334....................445",
            "....5333233334....................445",
            ".....5422333344...................445",
            "......5333334.....................555",
            ".......55544",
        ],
        ["braid"] =   // Flechtzopf: vorn über die Schulter, Haargummi in Akzentfarbe
        [
            "",
            "",
            "",
            "................5555555",
            ".............5554422334555",
            "...........55332442223234455",
            "..........5223324411111334445",
            ".........522331144111111244445",
            "........52221111442222311224445",
            ".......5122111224422223322224435",
            ".......512211324cc42222323224445",
            ".......52211144c..c4422322223445",
            ".......522114cc....cc42322322445",
            ".......52213c........c432232244355",
            "......51223c..........c44222244345",
            "......51224............cc434444345",
            "......51224..............434444345",
            "......51224..............434444445",
            "......52224..............434444445",
            "......52234..............434..c..45",
            ".....512334..............434.....45",
            ".....512334..............434.....45",
            "......52334..............434....445",
            "......52334..............434....445",
            "......52334..............434...445",
            "......52334..............434.4445",
            ".......5334..............444c445",
            ".......53324................445",
            ".......533234...............55",
            "........53235",
            ".......511224",
            ".......5222234",
            "........541114",
            "........5222224",
            ".......5113334",
            ".......511224",
            ".......522334",
            "........511224",
            "........522234",
            ".......511124",
            "......5222224",
            ".......54KLL4",
            "........53234",
            "........53234",
            "........54344",
            ".........544",
        ],
        ["pigtails"] =   // Zöpfe: zwei Zöpfe auf Ohrhöhe, Haargummis in Akzentfarbe
        [
            "",
            "",
            "",
            "................5555555",
            ".............5554432333555",
            "...........55223442323333255",
            "..........5122234412122333325",
            ".........512221244122122233325",
            "........51121122442232322223325",
            ".......5212111334422323332223245",
            ".......521211234cc42322333223325",
            ".......51111144c..c4422333222325",
            ".......511114cc....cc42333322325",
            ".......51113c........c4333322325",
            "......52113c..........c4432223245",
            "......52114............cc433332445",
            "......52114..............433332445",
            "......52114..............433335445",
            "......52114..............43345.545",
            "......52114..............434.....5",
            "......52114..............434.....5",
            "......53114..............434.....45",
            "......5313...............434....445",
            "......5313...............434....445",
            ".......5K3...............434....5K5",
            "......5LLL3..............434....5LL5",
            "......5LLL3..............444c...5LL5",
            ".....52MMM5.....................5MM35",
            ".....533435.....................52335",
            "....52333345....................523345",
            "....52233435....................4223345",
            "...522223334....................4222345",
            "...522222234....................4222235",
            "...522122234.....................412225",
            "...512112224.....................411225",
            "...512112224.....................4112225",
            "....52112224.....................4122235",
            "....52122234.....................322225",
            "....5222234.......................42235",
            ".....523344.......................43345",
            ".....533344.......................53445",
            "......5345.........................545",
            ".......55...........................5",
        ],
    };

    private static readonly ConcurrentDictionary<string, HairMasks> HairCache = new();

    /// <summary>Die Masken werden geteilt und dürfen nicht verändert werden.</summary>
    public static HairMasks GetHairMasks(string style) => HairCache.GetOrAdd(style, BuildHairMasks);

    private static HairMasks BuildHairMasks(string style)
    {
        var f = Mk();
        byte[]? b = null;
        var ear = true;
        string[]? grid = null;
        var drape = false;
        switch (style)
        {
            case "messy": grid = RefHair; break;
            case "long" or "wavy" or "braid" or "pigtails": grid = HairGrids[style]; drape = true; break;
            case "short": Cap(f, 2, _ => 25, _ => 34); break;
            case "sidepart":
                Cap(f, 2, x => Round(21 + (x - 29) * 0.4), _ => 34);
                for (var i = 0; i < 6; i++) Set(f, 33 + i, 17 + i, 2);
                break;
            case "quiff": Cap(f, 2, _ => 23, _ => 34); Disc(f, 33, 17.5, 5); Disc(f, 39, 16.5, 4.6); Disc(f, 29.5, 20, 3); break;
            case "buzz": Cap(f, 1, _ => 23, _ => 33); break;
            case "curly":
                Cap(f, 2, _ => 25, _ => 36);
                foreach (var (cx, cy) in new (double, double)[] { (28, 23), (30, 18), (35, 15), (41, 14), (47, 15), (51, 18), (54, 23), (54, 29), (53, 34), (32, 25), (37, 26), (42, 25), (46, 27) })
                    Disc(f, cx, cy, 2.9);
                break;
            case "afro":
                for (var y = 4; y < 48; y++)
                    for (var x = 20; x < 64; x++)
                        if (Sq(x - 41.5) + Sq(y - 25) <= Sq(15.6) && !(InSkull(x, y, 0) && x <= 45 && y > 25) && !(y > 38 && x < 48) && !(x < 30 && y > 33)) f[y * W + x] = 1;
                ear = false; break;
            case "bob": Cap(f, 2, _ => 25, _ => 42); Rect(f, 27, 24, 29, 40); ear = false; break;
            case "ponytail": Cap(f, 2, x => Round(23 + (x - 29) * 0.2), _ => 34); Capsule(f, 54, 24, 58, 32, 3); Capsule(f, 58, 32, 57, 41, 2.5); break;
            case "bun": Cap(f, 2, _ => 24, _ => 34); Disc(f, 47, 13.5, 4.4); break;
            case "spacebuns":
                Cap(f, 2, x => Round(23 + (x - 29) * 0.2), _ => 34); Disc(f, 32.5, 12.5, 4.4); Disc(f, 50, 13, 4.8); Set(f, 32.5, 12.5, 3); Set(f, 49, 12, 3);
                break;
            case "mohawk":   // Kamm vom Stirnansatz bis zum Hinterkopf, Seiten rasiert; Fächer aus Strähnen mit leichten Zacken
                for (var a = 136; a >= 26; a -= 2)
                {
                    double c = Math.Cos(Rad(a)), s = Math.Sin(Rad(a)), r = 16.5 + (a % 16 < 8 ? 1.5 : 0);
                    Capsule(f, 40.5 + 10.5 * c, 27.5 - 11.5 * s, 40.5 + r * c, 27.5 - (r + 1) * s, 1.6);
                }
                break;
            case "spiky":   // kurz mit spitzen Zacken rundherum
                Cap(f, 2, _ => 24, _ => 34);
                foreach (var a in new[] { 165, 140, 115, 90, 65, 40, 15 })
                {
                    double c = Math.Cos(Rad(a)), s = Math.Sin(Rad(a)), c0 = Math.Cos(Rad(a - 11)), s0 = Math.Sin(Rad(a - 11)), c1 = Math.Cos(Rad(a + 11)), s1 = Math.Sin(Rad(a + 11));
                    Tri(f, 40.5 + 12 * c0, 27.5 - 13 * s0, 40.5 + 12 * c1, 27.5 - 13 * s1, 40.5 + 19 * c, 27.5 - 20 * s);
                }
                break;
            case "mullet":   // vorne kurz, hinten lang bis auf die Schultern
                Cap(f, 2, _ => 24, _ => 34); Capsule(f, 52, 26, 55, 40, 4); Capsule(f, 55, 38, 58, 44, 2.4); Capsule(f, 51, 36, 52, 44, 2.2);
                break;
            case "bowl":   // Topfschnitt: gerader Pony bis zu den Brauen
                Cap(f, 2.5, _ => 26, _ => 37);
                for (var x = 28; x <= 45; x += 3) Set(f, x, 25, 2);
                break;
            case "undercut":   // oben lang und zur Seite gekämmt, Seiten raspelkurz (dunkler)
                Cap(f, 1, _ => 26, _ => 31);
                for (var y = 22; y < 40; y++) for (var x = 18; x < 66; x++) if (f[y * W + x] != 0) f[y * W + x] = 2;
                Cap(f, 2.4, _ => 21, _ => 21); Capsule(f, 30, 19, 47, 14.5, 3.4); Disc(f, 29.5, 21.5, 2.4);
                break;
            case "curtains":   // Mittelscheitel, Strähnen fallen zu beiden Seiten in die Stirn
                Cap(f, 2, x => Round(19 + Math.Abs(x - 37) * 0.6), _ => 35);
                for (var y = 15; y <= 19; y++) Set(f, 37, y, 2);
                break;
            case "dreads":   // Dreadlocks: dicke Strähnen hängen bis auf die Schultern
                Cap(f, 2, _ => 24, _ => 34);
                foreach (var (x0, y0, x1, y1) in new (double, double, double, double)[] { (30, 22, 29, 33), (33, 21, 32.5, 26), (49, 30, 50, 44), (52.5, 27, 54, 45), (56, 25, 58.5, 42) })
                {
                    Capsule(f, x0, y0, x1, y1, 1.7);
                    for (var k = 2; k < 12; k += 3) Set(f, x0 + (x1 - x0) * k / 12, y0 + (y1 - y0) * k / 12, 2);   // Wülste
                }
                break;
            case "topknot":   // Samurai-Knoten auf dem Hinterkopf
                Cap(f, 1, _ => 23, _ => 33); Disc(f, 48, 12.5, 3.6); Capsule(f, 47, 15, 46, 18, 2); Set(f, 47, 16, 3); Set(f, 48, 11, 3);
                break;
            case "sides":
                for (var y = 26; y <= 36; y++)
                    for (var x = 46; x < 58; x++)
                        if (InSkull(x, y, 1.5) && x >= 46 + Math.Max(0, 30 - y) * 1.3) f[y * W + x] = 1;
                break;
        }
        return new HairMasks(f, b, ear, grid, drape);
    }

    // ---------- Kopfbedeckungen (clip: ab dieser Zeile abwärts bleiben die Haare sichtbar), rig.js Z. 217–219 ----------
    public static readonly IReadOnlyDictionary<string, int> HatClip = new Dictionary<string, int>
    {
        ["none"] = 0, ["beanie"] = 25, ["pompom"] = 25, ["cap"] = 25, ["tophat"] = 22, ["cowboy"] = 22, ["crown"] = 22, ["chef"] = 22,
        ["santa"] = 25, ["party"] = 0, ["headband"] = 0, ["bow"] = 0, ["headphones"] = 0, ["catears"] = 0,
        ["wizard"] = 22, ["viking"] = 23, ["beret"] = 0, ["halo"] = 0,
        ["bucket"] = 25, ["pirate"] = 22, ["flowers"] = 0, ["antlers"] = 0, ["propeller"] = 24,
    };

    // Farbschlüssel für Kopfhörer-Muschel und Halszubehör (PHONE_KEY, NECK_KEY in rig.js)
    public static readonly IReadOnlyDictionary<char, int> PhoneKey = new Dictionary<char, int>
    {
        ['O'] = Code(Acc, 4), ['A'] = Code(Acc, 1), ['H'] = Code(Acc, 0), ['S'] = Code(Acc, 2), ['D'] = Code(Acc, 3),
    };

    public static readonly IReadOnlyDictionary<char, int> NeckKey = new Dictionary<char, int>
    {
        ['O'] = Code(Acc, 4), ['A'] = Code(Acc, 1), ['S'] = Code(Acc, 3), ['w'] = Fx("cord"),
    };

    public static readonly IReadOnlyDictionary<char, int> DiamondKey = new Dictionary<char, int>
    {
        ['o'] = Fx("glO"), ['a'] = Fx("white"), ['b'] = Fx("gl2"), ['c'] = Fx("gl3"),
    };

    public static readonly IReadOnlyDictionary<char, int> SkateKey = new Dictionary<char, int> { ['o'] = Fx("frame"), ['A'] = Code(Acc, 1), ['S'] = Code(Acc, 3) };

    public static readonly IReadOnlyDictionary<char, int> HeartKey = new Dictionary<char, int> { ['o'] = Fx("heartO"), ['a'] = Fx("heart1"), ['b'] = Fx("heart2") };

    public static readonly IReadOnlyDictionary<char, int> SkullKey = new Dictionary<char, int> { ['w'] = Fx("white"), ['e'] = Fx("eye") };
    public static readonly IReadOnlyDictionary<char, int> AntlerKey = new Dictionary<char, int> { ['o'] = Fx("brO"), ['a'] = Fx("br2"), ['b'] = Fx("br1") };
    public static readonly IReadOnlyDictionary<char, int> PropKey = new Dictionary<char, int> { ['r'] = Fx("gemB"), ['b'] = Fx("gold"), ['o'] = Fx("frame") };
    public static readonly IReadOnlyDictionary<char, int> AviatorKey = new Dictionary<char, int> { ['o'] = Fx("gold"), ['w'] = Fx("white"), ['a'] = Fx("avi1"), ['b'] = Fx("avi2") };
    public static readonly IReadOnlyDictionary<char, int> CateyeKey = new Dictionary<char, int> { ['o'] = Code(Acc, 3), ['p'] = Code(Acc, 1) };
    public static readonly IReadOnlyDictionary<char, int> PixelKey = new Dictionary<char, int> { ['o'] = Fx("eye"), ['w'] = Fx("white") };
    public static readonly IReadOnlyDictionary<char, int> SweatKey = new Dictionary<char, int> { ['o'] = Fx("glO"), ['a'] = Fx("gl1"), ['b'] = Fx("gl2") };
    public static readonly IReadOnlyDictionary<char, int> WhistleKey = new Dictionary<char, int> { ['o'] = Fx("canO"), ['a'] = Fx("can1"), ['b'] = Fx("canS") };
    public static readonly IReadOnlyDictionary<char, int> CameraKey = new Dictionary<char, int>
    {
        ['o'] = Fx("frame"), ['a'] = Fx("canS"), ['s'] = Fx("can1"), ['g'] = Fx("glO"), ['h'] = Fx("gl2"),
    };
    public static readonly IReadOnlyDictionary<char, int> HeroKey = new Dictionary<char, int> { ['o'] = Code(Acc, 4), ['a'] = Code(Acc, 1), ['w'] = Fx("white") };
    public static readonly IReadOnlyDictionary<char, int> TuxKey = new Dictionary<char, int> { ['o'] = Fx("frame"), ['A'] = Code(Acc, 1) };
    public static readonly IReadOnlyDictionary<char, int> SporranKey = new Dictionary<char, int> { ['o'] = Fx("brO"), ['a'] = Fx("br1"), ['b'] = Fx("br2") };
    public static readonly IReadOnlyDictionary<char, int> BunnyKey = new Dictionary<char, int> { ['o'] = Fx("mug3"), ['a'] = Fx("ham") };

    public static readonly IReadOnlyDictionary<char, int> MedalKey = new Dictionary<char, int>
    {
        ['o'] = Fx("beerO"), ['g'] = Fx("gold"), ['h'] = Fx("beerHi"), ['s'] = Fx("beer2"), ['a'] = Fx("beerHi"), ['b'] = Fx("gold"),
    };

    // Kostüme mit fester Farbe (COSTUMES in rig.js); Pfoten, Hufe, Schwanzquaste und Hörner
    public static readonly IReadOnlyDictionary<string, string> Costumes = new Dictionary<string, string> { ["panther"] = "#ec8fb5", ["cow"] = "#f4f0ea", ["dino"] = "#6cbf5a" };
    public static readonly IReadOnlyDictionary<char, int> PawKey = new Dictionary<char, int> { ['F'] = Code(Top, 1), ['G'] = Code(Top, 4) };
    public static readonly IReadOnlyDictionary<char, int> HoofKey = new Dictionary<char, int> { ['F'] = Fx("spot"), ['G'] = Fx("frame") };
    public static readonly IReadOnlyDictionary<char, int> TuftKey = new Dictionary<char, int> { ['o'] = Fx("frame"), ['s'] = Fx("spot") };
    public static readonly IReadOnlyDictionary<char, int> HornKey = new Dictionary<char, int> { ['o'] = Fx("mugO"), ['a'] = Fx("mug1"), ['b'] = Fx("mug3") };

    // Kragenspitzen hell, Schatten darunter (SHIRT_COLLAR in rig.js)
    public static readonly (int X, int Y)[] ShirtCollarLight = [(36, 41), (37, 41), (38, 41), (37, 42), (38, 42), (38, 43), (44, 41), (45, 41), (46, 41), (44, 42), (45, 42), (44, 43)];
    public static readonly (int X, int Y)[] ShirtCollarDark = [(36, 42), (37, 43), (38, 44), (39, 43), (46, 42), (45, 43), (44, 44), (43, 43)];

    // ---------- Gegenstände, rig.js Z. 226–236 ----------
    private static Dictionary<char, int> Key(params (char C, string Fx)[] k) => k.ToDictionary(e => e.C, e => Fx(e.Fx));

    // Flasche für Cola und Mate; vor Items, weil statische Felder in Reihenfolge initialisiert werden
    private static readonly string[] Bottle = [".ooo.", ".oro.", ".oao.", "oabbo", "oabbo", "olllo", "olwlo", "oabbo", "oabbo", ".ooo."];

    public static readonly IReadOnlyDictionary<string, RigItem> Items = new Dictionary<string, RigItem>
    {
        ["coffee"] = new("coffee", [-8, -11], [-5, -6], RefMug, Ch, Pose: [8, 82, 0.3], HideHand: true),
        ["water"] = new("water", [-4, -9], [-3, -6],
            ["ooooooo", "oaaaaao", "oaaaaao", "oabbbco", "oabbbco", "oabbbco", "oabbbco", "obbbcco", ".ooooo."],
            Key(('o', "glO"), ('a', "gl1"), ('b', "gl2"), ('c', "gl3"))),
        ["cigarette"] = new("cigarette", [-9, -2], [-5, -1],
            [".oooooooo.", "oeaaaaaffo", ".obbbbbffo", "..ooooooo."],
            Key(('e', "ember"), ('a', "cig1"), ('b', "cig2"), ('f', "cigF"), ('o', "mugO"))),
        ["lunch"] = new("lunch", [-7, -7], [-5, -5],
            ["...oooooo.", "..oaaaaaao", ".oaaaaaabo", "ollllllllo", "ohhhhhhhho", "oabbbbbbbo", ".oooooooo."],
            Key(('o', "brO"), ('a', "br1"), ('b', "br2"), ('l', "lettuce"), ('h', "ham")), Food: true),
        // Getränke: eins davon ist das Lieblingsgetränk (AvatarRecipe.Drink), das statt Wasser kommt
        ["beer"] = new("beer", [-4, -9], [-3, -6],
            [".ff.ff.", "offfffo", "oaaaaco", "obaaaco", "oaabaco", "oaaaaco", "obaaaco", "oaaaaco", ".ooooo."],
            Key(('o', "beerO"), ('f', "foam"), ('a', "beer1"), ('b', "beerHi"), ('c', "beer2"))),
        ["monster"] = new("monster", [-3, -9], [-2, -6],
            [".ssss.", "osssso", "owwwgo", "okwkgo", "okwkgo", "owkwgo", "owwwgo", "owwwgo", ".ssss."],
            Key(('o', "canO"), ('s', "canS"), ('w', "can1"), ('g', "can2"), ('k', "canK"))),
        ["cola"] = new("cola", [-3, -10], [-2, -7], Bottle,
            Key(('o', "colaO"), ('r', "red"), ('a', "cola1"), ('b', "cola2"), ('l', "red"), ('w', "white"))),
        ["mate"] = new("mate", [-3, -10], [-2, -7], Bottle,
            Key(('o', "mateO"), ('r', "blue"), ('a', "mate1"), ('b', "mate2"), ('l', "mateL"), ('w', "blue"))),
        ["tea"] = new("tea", [-4, -8], [-3, -5],
            ["oooooo..", "oddsdo..", "oaasaooo", "oattao.o", "oattao.o", "oaaabooo", "obbbbo..", ".oooo..."],
            Key(('o', "mugO"), ('a', "mug1"), ('b', "mug3"), ('d', "tea"), ('s', "teaStr"), ('t', "gold"))),
        ["cocktail"] = new("cocktail", [-4, -10], [-3, -7],
            ["..rrr..", ".rrrrr.", "...k.l.", "ooooolo", "owyyyyo", ".oyzyo.", "..ozo..", "...o...", "...o...", ".ooooo."],
            Key(('r', "red"), ('k', "brO"), ('l', "lime"), ('o', "glO"), ('y', "cocktail1"), ('z', "cocktail2"), ('w', "gl1"))),
        ["wine"] = new("wine", [-4, -10], [-3, -7],
            ["ooooooo", "owggggo", "ogggggo", "ohrrrdo", ".ohrdo.", "..ooo..", "...o...", "...o...", "...o...", ".ooooo."],
            Key(('o', "glO"), ('w', "white"), ('g', "gl1"), ('h', "wineHi"), ('r', "wine1"), ('d', "wine2"))),
        ["champagne"] = new("champagne", [-3, -11], [-2, -8],
            ["ooooo", "offfo", "ocwdo", "occdo", "owcdo", "occdo", ".odo.", "..o..", "..o..", "..o..", ".ooo."],
            Key(('o', "glO"), ('f', "foam"), ('c', "champ1"), ('d', "champ2"), ('w', "white"))),
        ["milkshake"] = new("milkshake", [-4, -11], [-3, -8],
            ["....rr.", "...r...", "..sswc.", ".swwwwc", "ooooooo", "opppppo", "opsppbo", "oppppbo", "opppbbo", ".opbbo.", "..ooo.."],
            Key(('o', "glO"), ('w', "cord"), ('c', "mug2"), ('p', "shake1"), ('b', "shake2"), ('r', "red"), ('s', "white"))),
        ["bubbletea"] = new("bubbletea", [-4, -11], [-3, -8],
            ["....s..", "....s..", "..oosoo", ".owwsww", "ooooooo", "ommmmno", "ommmmno", "ommmmno", "obmbmbo", ".obbbo.", "..ooo.."],
            Key(('o', "glO"), ('w', "gl1"), ('s', "shake2"), ('m', "mtea1"), ('n', "mtea2"), ('b', "boba"))),
        ["juice"] = new("juice", [-4, -9], [-3, -6],
            [".....oo.", "....oabo", "oooooabo", "owjjjoo.", "ojjjjko.", "ojjjjko.", "ojjjjko.", "ojjjkko.", ".ooooo.."],
            Key(('o', "glO"), ('w', "white"), ('j', "oj1"), ('k', "oj2"), ('a', "beerHi"), ('b', "oj2"))),
        // Essen: wird beim Benutzen wie das Mittagessen gegessen
        ["donut"] = new("donut", [-6, -7], [-5, -5],
            ["..ooooo..", ".oihiyio.", "oiriooibo", "oiio..oio", "odiiooido", ".odddddo.", "..ooooo.."],
            Key(('o', "doughO"), ('d', "dough1"), ('i', "icing"), ('h', "icingHi"), ('r', "red"), ('b', "blue"), ('y', "gold")), Food: true),
        ["icecream"] = new("icecream", [-4, -11], [-3, -8],
            ["..ooo..", ".oppwo.", "opppppo", "occccco", "onzyzno", ".nyzyn.", ".nzyzn.", "..nyn..", "..nzn..", "...n..."],
            Key(('o', "scoopO"), ('p', "scoop1"), ('w', "white"), ('c', "scoop2"), ('n', "brO"), ('z', "cone1"), ('y', "cone2")), Food: true),
        ["pizza"] = new("pizza", [-6, -7], [-5, -5],
            ["oooooooo", "orrrrrro", "ochcppco", ".occcpo.", ".opcco..", "..oco...", "..oo...."],
            Key(('o', "brO"), ('r', "crust"), ('c', "cheese"), ('h', "cheeseHi"), ('p', "sauce")), Food: true),
        ["croissant"] = new("croissant", [-6, -6], [-5, -5],
            ["...ooo...", ".ooahboo.", "oaabahbao", "obao.obao", ".oo...oo."],
            Key(('o', "brO"), ('a', "crois1"), ('b', "crois2"), ('h', "br1")), Food: true),
        ["banana"] = new("banana", [-5, -9], [-4, -6],
            [".......t", "......oo", ".....oao", ".....oab", "....oaab", "o..oaabo", "ooaaabo.", ".obbbo..", "..ooo..."],
            Key(('o', "banO"), ('a', "ban1"), ('b', "ban2"), ('t', "brO")), Food: true),
        // Sonstiges: die Spritze piekst beim Benutzen in die Wange
        ["syringe"] = new("syringe", [-10, -2], [-8, -1],
            ["...oooooooo.o.", "nnnolllllaaoso", "...olllllaaoso", "...oooooooo.o."],
            Key(('o', "syrO"), ('n', "needle"), ('l', "syrL"), ('a', "syr1"), ('s', "canS"))),
        ["phone"] = new("phone", [-4, -9], [-3, -7],
            ["ooooo", "ohsso", "oshso", "ossso", "ossso", "ossso", "ooboo", ".ooo."],
            Key(('o', "frame"), ('s', "screen"), ('h', "screenHi"), ('b', "canS"))),
        ["book"] = new("book", [-6, -8], [-7, -8],
            ["ooooooo.", "odrrrrro", "odrgggro", "odrrrrro", "odrrrrro", "odrrrrro", "oopppppo", ".ooooooo"],
            Key(('o', "frame"), ('d', "wine2"), ('r', "red"), ('g', "gold"), ('p', "cord"))),
        // Werkzeuge mit eigener Benutzen-Animation
        ["saber"] = new("saber", [0, 0], [0, 0], [], Key(), Tool: true, Dir: [0, -1]),
        ["rod"] = new("rod", [0, 0], [0, 0], [], Key(), Tool: true, Dir: [-0.6, -0.8]),
    };

    // Fisch an der Angel
    public static readonly string[] Fish = ["...oooo.....", "..obbbbo..oo", ".oebbbbbooto", "obbbbbbbbtto", ".owwwwwbooto", "..ooooo...oo"];
    public static readonly string[] FishWiggle = ["...oooo...oo", "..obbbbo.oto", ".oebbbbboott", "obbbbbbbbto.", ".owwwwwboo..", "..ooooo....."];
    public static readonly string[] FishLeap = [".oo.o", "obbbo", ".oo.o"];
    public static readonly IReadOnlyDictionary<char, int> FishKey = new Dictionary<char, int> { ['o'] = Fx("doughO"), ['b'] = Fx("oj1"), ['t'] = Fx("oj2"), ['w'] = Fx("cord"), ['e'] = Fx("eye") };
    // Zzz beim Dösen und Ausrufezeichen beim Biss
    public static readonly string[] ZSmall = ["ooo", ".o.", "ooo"], ZBig = ["oooo", "..o.", ".o..", "oooo"], Bang = ["o", "o", "o", ".", "o"];
    public static readonly IReadOnlyDictionary<char, int> ZzzKey = new Dictionary<char, int> { ['o'] = Fx("blue") };
    public static readonly IReadOnlyDictionary<char, int> BangKey = new Dictionary<char, int> { ['o'] = Fx("red") };
    public static readonly IReadOnlyDictionary<char, int> ReelKey = new Dictionary<char, int> { ['o'] = Fx("canO"), ['s'] = Fx("canS") };
}
