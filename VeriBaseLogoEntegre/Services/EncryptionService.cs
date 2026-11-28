using System.Security.Cryptography;
using System.Text;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Services
{
    /// <summary>
    /// AES-256/CBC ile şifreleme. Key ve IV appsettings.json (veya User Secrets /
    /// environment variable) üzerinden okunur - hardcoded DEĞİLDİR.
    /// Config'deki string ne uzunlukta olursa olsun SHA256/MD5 ile sabit
    /// 32/16 byte'a türetilir, böylece yanlış uzunluk yüzünden çalışma zamanı
    /// hatası almayız.
    /// </summary>
    public class EncryptionService : IEncryptionService
    {
        private readonly byte[] _key;
        private readonly byte[] _iv;
        private readonly ILogService _logService;
        public EncryptionService(IConfiguration configuration, ILogService logService)
        {
            _logService = logService;
            string rawKey = configuration["Encryption:Key"]
                ?? throw new InvalidOperationException("Encryption:Key appsettings.json içinde tanımlı değil!");
            string rawIv = configuration["Encryption:IV"]
                ?? throw new InvalidOperationException("Encryption:IV appsettings.json içinde tanımlı değil!");
            // Key -> 32 byte (AES-256), IV -> 16 byte (AES block size) sabit türetim
            _key = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
            using (MD5 md5 = MD5.Create())
                _iv = md5.ComputeHash(Encoding.UTF8.GetBytes(rawIv));
        }
        public string? Encrypt(string? plainText)
        {
            if (string.IsNullOrWhiteSpace(plainText))
                return null;
            try
            {
                byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
                using Aes aes = Aes.Create();
                aes.Key = _key;
                aes.IV = _iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using var encryptor = aes.CreateEncryptor();
                using MemoryStream ms = new MemoryStream();
                using (CryptoStream cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                {
                    cs.Write(plainBytes, 0, plainBytes.Length);
                    cs.FlushFinalBlock();
                }
                return Convert.ToBase64String(ms.ToArray());
            }
            catch (Exception ex)
            {
                // Fire-and-forget log - şifreleme hatası kritik, mutlaka kaydedilmeli
                _ = _logService.LogErrorAsync("EncryptionService.Encrypt", "Şifreleme hatası", ex);
                return null;
            }
        }
        public string? Decrypt(string? cipherText)
        {
            if (string.IsNullOrWhiteSpace(cipherText))
                return null;
            try
            {
                byte[] cipherBytes = Convert.FromBase64String(cipherText);
                using Aes aes = Aes.Create();
                aes.Key = _key;
                aes.IV = _iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using var decryptor = aes.CreateDecryptor();
                using MemoryStream ms = new MemoryStream(cipherBytes);
                using CryptoStream cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
                using StreamReader sr = new StreamReader(cs, Encoding.UTF8);
                return sr.ReadToEnd();
            }
            catch (Exception ex)
            {
                _ = _logService.LogErrorAsync("EncryptionService.Decrypt", "Şifre çözme hatası", ex);
                return null;
            }
        }
    }
}