namespace CoffeeBuddy.Client.Sound;

public enum Waveform { Square, Triangle }

/// <summary>Ein Ton: Frequenz in Hz (0 = Pause), Dauer, Wellenform.</summary>
public readonly record struct ChipNote(double Frequency, TimeSpan Duration, Waveform Wave = Waveform.Square);

public enum Jingle { Hello, Happy, Sad, Ping }

/// <summary>
/// 8-Bit-Klänge ohne Dateien: Rechteck-/Dreieckwelle mit kurzer Hüllkurve, als WAV (PCM 8 Bit mono) im Speicher.
/// </summary>
public static class ChiptuneSynth
{
    public const int SampleRate = 22050;
    public const int HeaderSize = 44;

    /// <summary>Lautstärke 0..1 (8-Bit-Rechteck ist sonst sehr laut).</summary>
    private const double Volume = 0.35;
    private static readonly TimeSpan Attack = TimeSpan.FromMilliseconds(4);
    private static readonly TimeSpan Release = TimeSpan.FromMilliseconds(30);

    public static IReadOnlyList<ChipNote> Notes(Jingle jingle) => jingle switch
    {
        // „Hallo“: kurzer Auftakt C-E-G-C
        Jingle.Hello => [N(523.25, 70), N(659.25, 70), N(783.99, 70), N(1046.5, 140)],
        // aufsteigend
        Jingle.Happy => [N(659.25, 60), N(783.99, 60), N(987.77, 60), N(1318.5, 160, Waveform.Triangle)],
        // absteigend, Dreieck klingt weicher
        Jingle.Sad => [N(392, 140, Waveform.Triangle), N(349.23, 140, Waveform.Triangle), N(293.66, 260, Waveform.Triangle)],
        // Pling
        Jingle.Ping => [N(1567.98, 50), N(2093, 120, Waveform.Triangle)],
        _ => [],
    };

    public static byte[] Wav(Jingle jingle) => Wav(Notes(jingle));

    public static byte[] Wav(IEnumerable<ChipNote> notes)
    {
        var samples = new List<byte>();
        foreach (var note in notes) Render(note, samples);
        return WithHeader(samples);
    }

    public static int SampleCount(TimeSpan duration) => (int)Math.Round(duration.TotalSeconds * SampleRate);

    private static ChipNote N(double hz, int ms, Waveform wave = Waveform.Square) => new(hz, TimeSpan.FromMilliseconds(ms), wave);

    private static void Render(ChipNote note, List<byte> samples)
    {
        int count = SampleCount(note.Duration);
        int attack = SampleCount(Attack), release = SampleCount(Release);
        for (int i = 0; i < count; i++)
        {
            double value = 0;
            if (note.Frequency > 0)
            {
                double phase = (i * note.Frequency / SampleRate) % 1.0;
                value = note.Wave == Waveform.Square
                    ? (phase < 0.5 ? 1 : -1)
                    : 1 - 4 * Math.Abs(phase - 0.5);
                double env = Math.Min(1, Math.Min((double)i / Math.Max(1, attack), (double)(count - i) / Math.Max(1, release)));
                value *= env * Volume;
            }
            samples.Add((byte)Math.Clamp((int)Math.Round(128 + value * 127), 0, 255));
        }
    }

    private static byte[] WithHeader(List<byte> samples)
    {
        var data = new byte[HeaderSize + samples.Count];
        using var w = new BinaryWriter(new MemoryStream(data));
        w.Write("RIFF"u8);
        w.Write(36 + samples.Count);
        w.Write("WAVE"u8);
        w.Write("fmt "u8);
        w.Write(16);                 // fmt-Chunk-Größe
        w.Write((short)1);           // PCM
        w.Write((short)1);           // mono
        w.Write(SampleRate);
        w.Write(SampleRate);         // Bytes pro Sekunde (8 Bit mono)
        w.Write((short)1);           // Block-Ausrichtung
        w.Write((short)8);           // Bits pro Sample
        w.Write("data"u8);
        w.Write(samples.Count);
        w.Write(samples.ToArray());
        return data;
    }
}
