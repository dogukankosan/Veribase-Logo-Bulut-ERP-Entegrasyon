using VeriBaseLogoEntegreService.Models;

namespace VeriBaseLogoEntegreService.Services.Interfaces
{
    public interface IBulutERPSettingsService
    {
        Task<(bool Success, BulutERPSettings? Settings, string? ErrorMessage)> GetSettingsAsync();
        Task<(bool Success, string? AccessToken, string? ErrorMessage)> EnsureValidTokenAsync();
    }
}