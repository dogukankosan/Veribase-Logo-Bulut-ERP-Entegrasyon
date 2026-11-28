using VeriBaseLogoEntegre.Models;

namespace VeriBaseLogoEntegre.Services.Interfaces
{
    public interface IUserService
    {
        Task<User?> GetByUsernameAsync(string username);
        Task<bool> ValidateCredentialsAsync(string username, string password);

        /// <summary>Users tablosu boşsa LOGO/admin kullanıcısını otomatik oluşturur.</summary>
        Task EnsureSeedUserAsync();
    }
}