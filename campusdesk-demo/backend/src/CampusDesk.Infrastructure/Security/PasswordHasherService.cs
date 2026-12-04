using System.Security.Cryptography;
using System.Text;

namespace CampusDesk.Infrastructure.Security;

public interface IPasswordHasherService
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string storedHash);
}

/// <summary>
/// PBKDF2-HMAC-SHA256 password hasher 100% compatible with legacy CampusDesk hashes:
/// format: pbkdf2_sha256$&lt;iterations&gt;$&lt;hex_salt&gt;$&lt;hex_derived_key&gt;
/// </summary>
public sealed class PasswordHasherService : IPasswordHasherService
{
    private const string AlgorithmPrefix = "pbkdf2_sha256";
    private const int DefaultIterations = 260_000;
    private const int DerivedKeyBytes = 32; // SHA-256 output length

    public string HashPassword(string password)
    {
        var saltBytes = RandomNumberGenerator.GetBytes(16);
        var saltHex = Convert.ToHexString(saltBytes).ToLowerInvariant();
        var dk = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            Encoding.UTF8.GetBytes(saltHex),
            DefaultIterations,
            HashAlgorithmName.SHA256,
            DerivedKeyBytes);
        return $"{AlgorithmPrefix}${DefaultIterations}${saltHex}${Convert.ToHexString(dk).ToLowerInvariant()}";
    }

    public bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrWhiteSpace(storedHash) || string.IsNullOrEmpty(password))
            return false;

        var parts = storedHash.Split('$', 4);
        if (parts.Length != 4 || !string.Equals(parts[0], AlgorithmPrefix, StringComparison.Ordinal))
            return false;

        if (!int.TryParse(parts[1], out var iterations) || iterations < 10_000)
            return false;

        var salt = parts[2];
        var expectedHex = parts[3];

        try
        {
            var expectedBytes = Convert.FromHexString(expectedHex);
            var actualBytes = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                Encoding.UTF8.GetBytes(salt),
                iterations,
                HashAlgorithmName.SHA256,
                expectedBytes.Length);
            return CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
        }
        catch
        {
            return false;
        }
    }
}
