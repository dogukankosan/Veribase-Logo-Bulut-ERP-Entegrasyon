using VeriBaseLogoEntegre.Models;

namespace VeriBaseLogoEntegre.Services.Interfaces
{
    public interface IBulutERPSettingsService
    {
        Task<(bool Success, string? ErrorMessage)> SaveSettingsAsync(BulutERPSettings settings);
        Task<(bool Success, BulutERPSettings? Settings, string? ErrorMessage)> GetSettingsAsync();
        Task<(bool Success, string? ErrorMessage)> DeleteSettingsAsync();

        /// <summary>OAuth2 password grant ile yeni token alır ve DB'ye kaydeder.</summary>
        Task<(bool Success, string? AccessToken, string? ErrorMessage)> GetTokenAsync();

        /// <summary>Mevcut token hâlâ geçerliyse onu döner, süresi 5 dk altındaysa yeniler.</summary>
        Task<(bool Success, string? AccessToken, string? ErrorMessage)> EnsureValidTokenAsync();

        /// <summary>Ayarları kaydeder, token alır ve basit bir SELECT ile test eder.</summary>
        Task<(bool Success, string? ErrorMessage)> TestConnectionAsync();

        /// <summary>
        /// DB'ye HİÇBİR ŞEY YAZMADAN, verilen ayarları doğrudan Logo'ya karşı test eder.
        /// Kaydetmeden önce doğrulama yapmak için kullanılır.
        /// </summary>
        Task<(bool Success, string? ErrorMessage)> TestSettingsAsync(BulutERPSettings settings);
    }
}