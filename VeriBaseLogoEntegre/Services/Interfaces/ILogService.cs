using VeriBaseLogoEntegre.Models;

namespace VeriBaseLogoEntegre.Services.Interfaces
{
    public interface ILogService
    {
        Task LogInfoAsync(string source, string message);
        Task LogSuccessAsync(string source, string message);
        Task LogWarningAsync(string source, string message);
        Task LogErrorAsync(string source, string message, Exception? ex = null);

        Task<IEnumerable<LogEntry>> GetRecentLogsAsync(int count = 200);

        Task<IEnumerable<LogEntry>> GetLogsAsync(
            LogSeverity? level = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? searchText = null,
            int maxCount = 1000);

        /// <summary>Verilen ID'lere sahip log kayıtlarını siler.</summary>
        Task<(bool Success, string? ErrorMessage)> DeleteLogsByIdsAsync(IEnumerable<long> ids);

        /// <summary>TÜM log kayıtlarını siler. Geri alınamaz.</summary>
        Task<(bool Success, string? ErrorMessage)> DeleteAllLogsAsync();
    }
}