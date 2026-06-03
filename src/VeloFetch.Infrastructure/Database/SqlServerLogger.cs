using System;
using System.Data;
using System.Threading.Tasks;
using Dapper;
using VeloFetch.Core.Entities;
using VeloFetch.Core.Interfaces;

namespace VeloFetch.Infrastructure.Database
{
    public class SqlServerLogger : IAppLogger
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public SqlServerLogger(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        }

        private async Task WriteLogAsync(AppLogLevel level, string source, string message, string? exception)
        {
            try
            {
                using var connection = await _connectionFactory.CreateOpenConnectionAsync();

                var parameters = new DynamicParameters();
                parameters.Add("@LogLevel", level.ToString());
                parameters.Add("@Message", string.IsNullOrWhiteSpace(message) ? "(empty log message)" : message);
                parameters.Add("@Exception", exception);
                parameters.Add("@Source", NormalizeSource(source));

                var command = new CommandDefinition(
                    StoredProcedures.AddLog,
                    parameters,
                    commandType: CommandType.StoredProcedure
                );

                await connection.ExecuteAsync(command);
            }
            catch
            {
                // Fallback to diagnostics trace so logger errors do not crash the application
                System.Diagnostics.Debug.WriteLine($"[Database Logger Failure] [{level}] Source: {source} | Message: {message} | Exception: {exception}");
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
