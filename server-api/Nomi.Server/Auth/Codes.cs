using System.Security.Cryptography;
using System.Text;

namespace Nomi.Server.Auth;

/// Codes lisibles à recopier depuis un email (Crockford base32, sans I, L, O, U).
public static class Codes
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static string New(int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++) chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }

    /// « K7Q2M-9XD3F » pour l'affichage ; la saisie accepte tirets, espaces et minuscules.
    public static string Display(string code) => code.Length <= 5 ? code : $"{code[..5]}-{code[5..]}";

    public static string Normalize(string input)
    {
        var builder = new StringBuilder(input.Length);
        foreach (var c in input.ToUpperInvariant())
        {
            var mapped = c switch { 'O' => '0', 'I' or 'L' => '1', _ => c };
            if (Alphabet.Contains(mapped)) builder.Append(mapped);
        }
        return builder.ToString();
    }

    public static string Hash(string scope, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{scope}:{Normalize(code)}")));

    public static bool Matches(string scope, string code, string storedHash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(scope, code)), Encoding.ASCII.GetBytes(storedHash));
}
