using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace NovaOS.Core;

// Zugang zu NovaOS, gespeichert ist nur ein Prüfwert
public static class Access
{
    public const string Current = "I2gkxtGNaedEkulg0K5tsQ==.RSBu++0rcwaDr+HX04SJCDSDK0q1+r+a1l/ZBm2PF4A=";
    private const int Rounds = 200_000;

    // Groß und klein, Leerzeichen und Striche zählen nicht
    public static bool Matches(string entered, string stamp = Current)
    {
        var parts = stamp.Split('.');
        var text = new string(entered.Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();
        return CryptographicOperations.FixedTimeEquals(Derive(Encoding.ASCII.GetBytes(text), Convert.FromBase64String(parts[0]), Rounds), Convert.FromBase64String(parts[1]));
    }

    // PBKDF2 mit HMAC-SHA256, ein Block
    public static byte[] Derive(byte[] password, byte[] salt, int rounds)
    {
        var block = new byte[salt.Length + 4];
        salt.CopyTo(block, 0);
        BinaryPrimitives.WriteInt32BigEndian(block.AsSpan(salt.Length), 1);
        using var hmac = new HMACSHA256(password);
        var step = hmac.ComputeHash(block);
        var result = (byte[])step.Clone();
        for (var round = 1; round < rounds; round++)
        {
            hmac.TryComputeHash(step, step, out _);
            for (var i = 0; i < result.Length; i++)
                result[i] ^= step[i];
        }
        return result;
    }
}
