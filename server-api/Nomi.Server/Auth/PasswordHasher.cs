using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace Nomi.Server.Auth;

/// Hachage Argon2id — jamais de mot de passe en clair, sel moderne, format
/// versionné « a2$iterations$memory$parallelism$salt$hash » pour migration future.
public static class PasswordHasher
{
    private const int Iterations = 3;
    private const int MemoryKb = 64 * 1024;
    private const int Parallelism = 2;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Derive(password, salt);
        return $"a2${Iterations}${MemoryKb}${Parallelism}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        var parts = stored.Split('$');
        if (parts is not ["a2", var it, var mem, var par, var saltB64, var hashB64]) return false;
        if (!int.TryParse(it, out var iterations) || iterations > Iterations + 10) return false;
        var salt = Convert.FromBase64String(saltB64);
        var expected = Convert.FromBase64String(hashB64);
        var actual = Derive(password, salt, iterations, int.Parse(mem), int.Parse(par));
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static byte[] Derive(string password, byte[] salt, int iterations = Iterations, int memoryKb = MemoryKb, int parallelism = Parallelism)
    {
        using var argon = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            DegreeOfParallelism = parallelism,
            MemorySize = memoryKb,
            Iterations = iterations,
        };
        return argon.GetBytes(HashBytes);
    }
}
