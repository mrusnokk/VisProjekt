using System.Security.Cryptography;
using System.Text;
using BikeShare.Domain.Common;

namespace BikeShare.Domain.Security;

public static class PasswordHasher
{
    public static string GenerateSalt()
    {
        var bytes = RandomNumberGenerator.GetBytes(16);
        return Convert.ToBase64String(bytes);
    }

    public static string ComputeHash(string password, string salt)
    {
        if (string.IsNullOrEmpty(password))
            throw new DomainValidationException("Heslo nesmí být prázdné.");

        var combined = Encoding.UTF8.GetBytes(password + ":" + salt);
        var hash = SHA1.HashData(combined);
        return Convert.ToHexString(hash);
    }

    public static bool Verify(string password, string salt, string expectedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(salt) || string.IsNullOrEmpty(expectedHash))
            return false;

        var actualHash = ComputeHash(password, salt);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(actualHash),
            Encoding.UTF8.GetBytes(expectedHash));
    }
}

public sealed record UserContext(int UserId, string Jmeno, string Email, RoleUzivatele Role);
