using Dapper;
using VeriBaseLogoEntegre.Data;
using VeriBaseLogoEntegre.Models;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Services
{
    public class UserService : IUserService
    {
        private readonly IDbConnectionFactory _connectionFactory;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ILogService _logService;
        public UserService(IDbConnectionFactory connectionFactory, IPasswordHasher passwordHasher, ILogService logService)
        {
            _connectionFactory = connectionFactory;
            _passwordHasher = passwordHasher;
            _logService = logService;
        }
        public async Task<User?> GetByUsernameAsync(string username)
        {
            using var connection = _connectionFactory.CreateConnection();
            return await connection.QueryFirstOrDefaultAsync<User>(
                "SELECT * FROM Users WHERE Username = @Username", new { Username = username });
        }
        public async Task<bool> ValidateCredentialsAsync(string username, string password)
        {
            try
            {
                User? user = await GetByUsernameAsync(username);
                if (user == null)
                {
                    await _logService.LogWarningAsync(nameof(UserService), $"Login denemesi başarısız - kullanıcı bulunamadı: {username}");
                    return false;
                }
                bool valid = _passwordHasher.VerifyPassword(password, user.PasswordSalt, user.PasswordHash);
                if (!valid)
                    await _logService.LogWarningAsync(nameof(UserService), $"Login denemesi başarısız - hatalı şifre: {username}");
                return valid;
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(nameof(UserService), "ValidateCredentialsAsync hatası", ex);
                return false;
            }
        }
        public async Task EnsureSeedUserAsync()
        {
            try
            {
                using var connection = _connectionFactory.CreateConnection();
                int count = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Users");
                if (count > 0)
                    return;
                var (hash, salt) = _passwordHasher.HashPassword("admin");
                await connection.ExecuteAsync(
                    "INSERT INTO Users (Username, PasswordHash, PasswordSalt, CreatedAt) VALUES (@Username, @PasswordHash, @PasswordSalt, @CreatedAt)",
                    new { Username = "LOGO", PasswordHash = hash, PasswordSalt = salt, CreatedAt = DateTime.Now });
                await _logService.LogSuccessAsync(nameof(UserService), "İlk kullanıcı (LOGO) otomatik oluşturuldu.");
            }
            catch (Exception ex)
            {
                await _logService.LogErrorAsync(nameof(UserService), "EnsureSeedUserAsync hatası", ex);
            }
        }
    }
}