using System.Security.Cryptography;

namespace ExamSphere.Api.Services;

public sealed class PasswordService
{
    private const int Iterations = 310_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private static readonly Lazy<string> DummyHash = new(() =>
        new PasswordService().Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));

    // Perform the same PBKDF2 work for unknown/inactive accounts to reduce
    // timing differences that could otherwise help enumerate registered emails.
    public bool VerifyUnknownUser(string password) => Verify(password, DummyHash.Value);

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string storedHash)
    {
        try
        {
            var parts = storedHash.Split('.');
            if (parts.Length != 4 || parts[0] != "v1" || !int.TryParse(parts[1], out var iterations)) return false;
            if (iterations < 100_000 || iterations > 2_000_000) return false;
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            if (salt.Length != SaltSize || expected.Length != KeySize) return false;
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, KeySize);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or CryptographicException)
        {
            return false;
        }
    }
}
