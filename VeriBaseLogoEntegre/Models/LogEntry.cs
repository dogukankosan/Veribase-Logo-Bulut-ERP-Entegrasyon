namespace VeriBaseLogoEntegre.Models
{
    /// <summary>
    /// Not: Microsoft.Extensions.Logging.LogLevel ile isim çakışmasını önlemek
    /// için "LogSeverity" adı kullanıldı (LogLevel değil).
    /// </summary>
    public enum LogSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2,
        Success = 3
    }
    /// <summary>
    /// Loglar tablosuna karşılık gelen model.
    /// </summary>
    public class LogEntry
    {
        public long Id { get; set; }
        public LogSeverity Level { get; set; }
        public string Source { get; set; } = string.Empty;   // örn: "BulutERPService.CreateInvoiceAsync"
        public string Message { get; set; } = string.Empty;
        public string? ExceptionDetail { get; set; }          // StackTrace vs.
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}