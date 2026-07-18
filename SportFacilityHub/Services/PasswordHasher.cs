using System.Security.Cryptography;

namespace SportFacilityHub.Services
{
    /// <summary>
    /// Salted PBKDF2-HMAC-SHA256 password hashing, used for both the
    /// staff/admin accounts and the student portal accounts. Equivalent to
    /// the python app's hashlib.pbkdf2_hmac("sha256", ..., 100_000) scheme.
    /// </summary>
    public static class PasswordHasher
    {
        private const int Iterations = 100_000;
        private const int SaltSizeBytes = 16;
        private const int HashSizeBytes = 32;

        public static string GenerateSalt()
        {
            var bytes = RandomNumberGenerator.GetBytes(SaltSizeBytes);
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        public static string Hash(string password, string saltHex)
        {
            var salt = Convert.FromHexString(saltHex);
            var hash = Rfc2898DeriveBytes.Pbkdf2(
                password ?? string.Empty, salt, Iterations, HashAlgorithmName.SHA256, HashSizeBytes);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        public static bool Verify(string password, string saltHex, string expectedHashHex)
        {
            if (string.IsNullOrEmpty(saltHex) || string.IsNullOrEmpty(expectedHashHex))
                return false;
            var actual = Hash(password, saltHex);
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(actual), Convert.FromHexString(expectedHashHex));
        }
    }
}
