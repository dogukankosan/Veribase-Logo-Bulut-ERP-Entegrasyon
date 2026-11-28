using System.Security.Cryptography;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Services
{
    /// <summary>
    /// PBKDF2 (Rfc2898DeriveBytes) tabanlı şifre hashleme. Ek NuGet paketi gerekmez,
    /// .NET'in kendi kriptografi kütüphanesini kullanır. 100.000 iterasyon + rastgele
    /// 16 byte salt ile brute-force/rainbow-table saldırılarına karşı güçlüdür.
    /// Karşılaştırma sabit zamanlıdır (timing attack'e karşı FixedTimeEquals).
    /// </summary>
    public class PasswordHasher : IPasswordHasher
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int Iterations = 100_000;
        public (string Hash, string Salt) HashPassword(string password)
        {
            byte[] saltBytes = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] hashBytes = Rfc2898DeriveBytes.Pbkdf2(
                password, saltBytes, Iterations, HashAlgorithmName.SHA256, HashSize);
            return (Convert.ToBase64String(hashBytes), Convert.ToBase64String(saltBytes));
        }
        public bool VerifyPassword(string password, string salt, string hash)
        {
            byte[] saltBytes = Convert.FromBase64String(salt);
            byte[] expectedHash = Convert.FromBase64String(hash);
            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password, saltBytes, Iterations, HashAlgorithmName.SHA256, HashSize);
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
    }
}