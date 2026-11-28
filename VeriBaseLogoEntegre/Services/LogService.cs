using Dapper;
using VeriBaseLogoEntegre.Data;
using VeriBaseLogoEntegre.Models;
using VeriBaseLogoEntegre.Services.Interfaces;

namespace VeriBaseLogoEntegre.Services
{
    public class LogService : ILogService
    {
        private readonly IDbConnectionFactory _connectionFactory;
        private readonly ILogger<LogService> _consoleLogger;
        public LogService(IDbConnectionFactory connectionFactory, ILogger<LogService> consoleLogger)
        {
            _connectionFactory = connectionFactory;
            _consoleLogger = consoleLogger;
        }
        public Task LogInfoAsync(string source, string message) =>
            WriteAsync(LogSeverity.Info, source, message, null);
        public Task LogSuccessAsync(string source, string message) =>
            WriteAsync(LogSeverity.Success, source, message, null);
        public Task LogWarningAsync(string source, string message) =>
            WriteAsync(LogSeverity.Warning, source, message, null);
        public Task LogErrorAsync(string source, string message, Exception? ex = null) =>
            WriteAsync(LogSeverity.Error, source, message, ex);
        private async Task WriteAsync(LogSeverity level, string source, string message, Exception? ex)
        {
            try
            {
                const string sql = @"
                    INSERT INTO Logs (Level, Source, Message, ExceptionDetail, CreatedAt)
                    VALUES (@Level, @Source, @Message, @ExceptionDetail, @CreatedAt)";
                using var connection = _connectionFactory.CreateConnection();
                await connection.ExecuteAsync(sql, new
                {
                    Level = (int)level,
                    Source = source,
                    Message = message,
                    ExceptionDetail = ex != null ? $"{ex.Message}\n{ex.StackTrace}" : null,
                    CreatedAt = DateTime.Now
                });
            }
            catch (Exception logEx)
            {
                _consoleLogger.LogError(logEx,
                    "Logs tablosuna yazılamadı! Orijinal mesaj: [{Level}] {Source} - {Message}",
                    level, source, message);
            }
        }
        public async Task<IEnumerable<LogEntry>> GetRecentLogsAsync(int count = 200)
        {
            return await GetLogsAsync(maxCount: count);
        }
        public async Task<IEnumerable<LogEntry>> GetLogsAsync(
            LogSeverity? level = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? searchText = null,
            int maxCount = 1000)
        {
            try
            {
                List<string> conditions = new List<string>();
                DynamicParameters parameters = new DynamicParameters();
                if (level.HasValue)
                {
                    conditions.Add("Level = @Level");
                    parameters.Add("Level", (int)level.Value);
                }
                if (fromDate.HasValue)
                {
                    conditions.Add("CreatedAt >= @FromDate");
                    parameters.Add("FromDate", fromDate.Value.Date);
                }
                if (toDate.HasValue)
                {
                    conditions.Add("CreatedAt < @ToDate");
                    parameters.Add("ToDate", toDate.Value.Date.AddDays(1));
                }
                if (!string.IsNullOrWhiteSpace(searchText))
                {
                    conditions.Add("(Source LIKE @Search OR Message LIKE @Search OR ExceptionDetail LIKE @Search)");
                    parameters.Add("Search", $"%{searchText.Trim()}%");
                }
                string whereClause = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";
                string sql = $@"
                    SELECT TOP (@MaxCount) Id, Level, Source, Message, ExceptionDetail, CreatedAt
                    FROM Logs
                    {whereClause}
                    ORDER BY Id DESC";
                parameters.Add("MaxCount", maxCount);
                using var connection = _connectionFactory.CreateConnection();
                return await connection.QueryAsync<LogEntry>(sql, parameters);
            }
            catch (Exception ex)
            {
                _consoleLogger.LogError(ex, "GetLogsAsync hatası");
                return Enumerable.Empty<LogEntry>();
            }
        }
        public async Task<(bool Success, string? ErrorMessage)> DeleteLogsByIdsAsync(IEnumerable<long> ids)
        {
            try
            {
                var idList = ids?.Distinct().ToList() ?? new List<long>();
                if (idList.Count == 0)
                    return (false, "Silinecek kayıt seçilmedi.");
                using (var connection = _connectionFactory.CreateConnection())
                {
                    await connection.ExecuteAsync("DELETE FROM Logs WHERE Id IN @Ids", new { Ids = idList });
                }
                // Silme işleminin kendisini de logla (denetim izi)
                await LogWarningAsync(nameof(LogService), $"{idList.Count} log kaydı seçilerek silindi.");
                return (true, null);
            }
            catch (Exception ex)
            {
                _consoleLogger.LogError(ex, "DeleteLogsByIdsAsync hatası");
                return (false, ex.Message);
            }
        }
        public async Task<(bool Success, string? ErrorMessage)> DeleteAllLogsAsync()
        {
            try
            {
                int totalBefore;
                using (var connection = _connectionFactory.CreateConnection())
                {
                    totalBefore = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Logs");
                    await connection.ExecuteAsync("DELETE FROM Logs");
                }
                await LogWarningAsync(nameof(LogService), $"Tüm log kayıtları silindi (toplam {totalBefore} kayıt).");
                return (true, null);
            }
            catch (Exception ex)
            {
                _consoleLogger.LogError(ex, "DeleteAllLogsAsync hatası");
                return (false, ex.Message);
            }
        }
    }
}