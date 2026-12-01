using System.Security.Cryptography;
using System.Text;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Server;

/// <summary>
/// Freischalt-Codes ohne Liste: 5 Zufallsbytes plus 5 Bytes HMAC-SHA256 über Option und Zufallsteil mit
/// <see cref="CoffeeBuddyOptions.UnlockSecret"/>, als Crockford-Base32 „XXXX-XXXX-XXXX-XXXX“. Wer das Geheimnis nicht kennt,
/// kann keine gültigen Codes bauen; dass jeder Code nur einmal gilt, merkt sich <see cref="UnlockStore"/>.
/// </summary>
public static class UnlockCodes
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int Part = 5;

    /// <summary>Erzeugt <paramref name="count"/> neue Codes für die Premium-Option <paramref name="item"/>.</summary>
    public static IReadOnlyList<string> Generate(string secret, string item, int count)
    {
        if (string.IsNullOrWhiteSpace(secret)) throw new ArgumentException("Kein UnlockSecret konfiguriert.", nameof(secret));
        if (AvatarShop.Premium.All(p => p.Id != item)) throw new ArgumentException($"Unbekannte Premium-Option: {item}", nameof(item));
        var codes = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var payload = RandomNumberGenerator.GetBytes(Part);
            codes.Add(Format([.. payload, .. Mac(secret, item, payload)]));
        }
        return codes;
    }

    /// <summary>Prüft den Code; liefert die freigeschaltete Option und den normalisierten Code oder null.</summary>
    public static (string Item, string Normalized)? Verify(string secret, string? code)
    {
        if (string.IsNullOrWhiteSpace(secret) || Decode(code) is not { } bytes) return null;
        var payload = bytes[..Part];
        foreach (var p in AvatarShop.Premium)
            if (CryptographicOperations.FixedTimeEquals(bytes.AsSpan(Part), Mac(secret, p.Id, payload)))
                return (p.Id, Format(bytes));
        return null;
    }

    private static byte[] Mac(string secret, string item, byte[] payload) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{item}:{Convert.ToHexString(payload)}"))[..Part];

    private static string Format(byte[] bytes)
    {
        var sb = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in bytes)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                sb.Append(Alphabet[(buffer >> bits) & 31]);
            }
        }
        var s = sb.ToString();   // 10 Bytes = 16 Zeichen
        return string.Join("-", Enumerable.Range(0, 4).Select(i => s.Substring(i * 4, 4)));
    }

    private static byte[]? Decode(string? code)
    {
        var chars = (code ?? "").ToUpperInvariant().Where(c => c is not ('-' or ' ')).Select(c => c switch
        {
            'O' => '0',
            'I' or 'L' => '1',
            _ => c,
        }).ToArray();
        if (chars.Length != 16) return null;
        var bytes = new List<byte>(2 * Part);
        int buffer = 0, bits = 0;
        foreach (var c in chars)
        {
            var v = Alphabet.IndexOf(c);
            if (v < 0) return null;
            buffer = (buffer << 5) | v;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)((buffer >> bits) & 255));
            }
        }
        return [.. bytes];
    }
}
