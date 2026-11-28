using VeriBaseLogoEntegre.Models;

namespace VeriBaseLogoEntegre.Services.Interfaces
{
    public interface IVeribaseSettingsService
    {
        Task<(bool Success, string? ErrorMessage)> SaveSettingsAsync(VeribaseSettings settings);
        Task<(bool Success, VeribaseSettings? Settings, string? ErrorMessage)> GetSettingsAsync();
        Task<(bool Success, string? ErrorMessage)> DeleteSettingsAsync();

        /// <summary>Jeton Alma isteği atar, dönen access_token'ı DB'ye kaydeder.</summary>
        Task<(bool Success, string? AccessToken, string? ErrorMessage)> GetTokenAsync();

        /// <summary>Mevcut token hâlâ geçerliyse onu döner, süresi dolmuşsa/yaklaşmışsa yeniler.</summary>
        Task<(bool Success, string? AccessToken, string? ErrorMessage)> EnsureValidTokenAsync();

        /// <summary>Ayarları kaydeder, token alır ve test amaçlı ufak bir sipariş sorgusu atar.</summary>
        Task<(bool Success, string? ErrorMessage)> TestConnectionAsync();

        /// <summary>
        /// DB'ye HİÇBİR ŞEY YAZMADAN, verilen ayarları doğrudan Veribase'e karşı test eder.
        /// Kaydetmeden önce doğrulama yapmak için kullanılır.
        /// </summary>
        Task<(bool Success, string? ErrorMessage)> TestSettingsAsync(VeribaseSettings settings);
    }
}