using VeriBaseLogoEntegreService.Models;

namespace VeriBaseLogoEntegreService.Services.Interfaces
{
    public interface ILogService
    {
        Task LogInfoAsync(string source, string message);
        Task LogSuccessAsync(string source, string message);
        Task LogWarningAsync(string source, string message);
        Task LogErrorAsync(string source, string message, Exception? ex = null);
    }
}