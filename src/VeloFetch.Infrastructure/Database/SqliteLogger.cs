using System;
using System.Threading.Tasks;
using Dapper;
using VeloFetch.Core.Entities;
using VeloFetch.Core.Interfaces;

namespace VeloFetch.Infrastructure.Database
{
    public sealed class SqliteLogger : IAppLogger
    {
        private readonly ISqliteConnectionFactory _connectionFactory;

        public SqliteLogger(ISqliteConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        }

        private async Task WriteLogAsync(AppLogLevel level, string source, string message, string? exception)
        {
            try
            {
                using var connection = await _connectionFactory.CreateOpenConnectionAsync();
                const string sql = @"
                    INSERT INTO ApplicationLogs (LogLevel, Message, Exception, Source, CreatedAt)
                    VALUES (@LogLevel, @Message, @Exception, @Source, datetime('now'));";

                await connection.ExecuteAsync(sql, new
                {
                    LogLevel = level.ToString(),
                    Message = string.IsNullOrWhiteSpace(message) ? "(empty log message)" : message,
                    Exception = exception,
                    Source = NormalizeSource(source)
                });
            }
            catch
            {
                System.Diagnostics.Debug.WriteLine($"[SQLite Logger Failure] [{level}] Source: {source} | Message: {message} | Exception: {exception}");
            }
        }

        private static string NormalizeSource(string source)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return "Application";
            }

            return source.Length <= 200 ? source : source.Substring(0, 200);
        }

        public Task LogInfoAsync(string source, string message)
        {
            return WriteLogAsync(AppLogLevel.Info, source, message, null);
        }

        public Task LogWarningAsync(string source, string message)
        {
            return WriteLogAsync(AppLogLevel.Warning, source, message, null);
        }

        public Task LogErrorAsync(string source, string message, string? exception = null)
        {
            return WriteLogAsync(AppLogLevel.Error, source, message, exception);
        }

        public Task LogCriticalAsync(string source, string message, string? exception = null)
        {
            return WriteLogAsync(AppLogLevel.Critical, source, message, exception);
        }
    }
}
