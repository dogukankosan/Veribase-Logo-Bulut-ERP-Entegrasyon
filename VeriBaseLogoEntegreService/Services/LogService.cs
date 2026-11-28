using Dapper;
using VeriBaseLogoEntegreService.Data;
using VeriBaseLogoEntegreService.Models;
using VeriBaseLogoEntegreService.Services.Interfaces;

namespace VeriBaseLogoEntegreService.Services
{
    /// <summary>
    /// Web projesiyle AYNI Logs tablosuna yazar. Loglama işleminin kendisi asla
    /// exception fırlatıp servis sürecini etkilememeli - try/catch her zaman var.
    /// </summary>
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
    }
}