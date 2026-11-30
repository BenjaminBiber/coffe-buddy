namespace CoffeeBuddy.Avatar;

/// <summary>Ganzzahlige, pixelscharfe Skalierung der Rig-Frames in physischen Pixeln.</summary>
public static class PixelScaler
{
    /// <summary>Skalierungsfaktor für einen DPI-Faktor (1.0 = 100 %): 2 Pixel pro Rig-Pixel bei 100 %, gerundet.</summary>
    public static int Factor(double dpiScale) =>
        Math.Max(1, (int)Math.Round(2 * dpiScale, MidpointRounding.AwayFromZero));

    /// <summary>Anzeigegröße in DIP, damit das Bitmap genau <paramref name="pixels"/> physische Pixel belegt.</summary>
    public static double DisplaySize(int pixels, double dpiScale) => pixels / (dpiScale > 0 ? dpiScale : 1);

    /// <summary>Nearest-Neighbor-Vergrößerung eines 4-Byte-Pixelpuffers um den Faktor <paramref name="factor"/>.</summary>
    public static byte[] Scale(byte[] pixels, int width, int height, int factor)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(factor, 1);
        if (factor == 1) return (byte[])pixels.Clone();
        int sw = width * factor;
        var result = new byte[sw * height * factor * 4];
        for (int y = 0; y < height * factor; y++)
        {
            int srcRow = (y / factor) * width * 4;
            int dstRow = y * sw * 4;
            for (int x = 0; x < sw; x++)
                Buffer.BlockCopy(pixels, srcRow + (x / factor) * 4, result, dstRow + x * 4, 4);
        }
        return result;
    }

    /// <summary>Spiegelt horizontal (vertauscht die Spalten).</summary>
    public static byte[] Mirror(byte[] pixels, int width, int height)
    {
        var result = new byte[pixels.Length];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                Buffer.BlockCopy(pixels, (y * width + x) * 4, result, (y * width + width - 1 - x) * 4, 4);
        return result;
    }

    /// <summary>RGBA → BGRA (für Bgra32).</summary>
    public static byte[] RgbaToBgra(byte[] rgba)
    {
        var result = (byte[])rgba.Clone();
        for (int i = 0; i < result.Length; i += 4)
            (result[i], result[i + 2]) = (result[i + 2], result[i]);
        return result;
    }
}
