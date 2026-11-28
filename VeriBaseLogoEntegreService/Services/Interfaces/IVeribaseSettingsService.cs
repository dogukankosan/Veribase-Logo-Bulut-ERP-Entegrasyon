using VeriBaseLogoEntegreService.Models;

namespace VeriBaseLogoEntegreService.Services.Interfaces
{
    public interface IVeribaseSettingsService
    {
        Task<(bool Success, VeribaseSettings? Settings, string? ErrorMessage)> GetSettingsAsync();
        Task<(bool Success, string? AccessToken, string? ErrorMessage)> EnsureValidTokenAsync();
    }
}