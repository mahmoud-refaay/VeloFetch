using System;

namespace VeloFetch.Core.Entities
{
    public class AppLog
    {
        public long Id { get; set; }
        public AppLogLevel LogLevel { get; set; } = AppLogLevel.Info;
        public string Message { get; set; } = string.Empty;
        public string? Exception { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string? Source { get; set; }
    }
}
