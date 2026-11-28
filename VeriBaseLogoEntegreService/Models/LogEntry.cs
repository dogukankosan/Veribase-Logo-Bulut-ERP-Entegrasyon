namespace VeriBaseLogoEntegreService.Models
{
    public enum LogSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2,
        Success = 3
    }
    public class LogEntry
    {
        public long Id { get; set; }
        public LogSeverity Level { get; set; }
        public string Source { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? ExceptionDetail { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}