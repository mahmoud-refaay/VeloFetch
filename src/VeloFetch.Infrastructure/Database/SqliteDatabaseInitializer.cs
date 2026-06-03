using System;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.Sqlite;

namespace VeloFetch.Infrastructure.Database
{
    public static class SqliteDatabaseInitializer
    {
        public static async Task InitializeAsync(DatabaseOptions options, CancellationToken cancellationToken = default)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (string.IsNullOrWhiteSpace(options.ConnectionString))
            {
                throw new ArgumentException("ConnectionString is not set in DatabaseOptions.", nameof(options));
            }

            using var connection = new SqliteConnection(options.ConnectionString);
            await connection.OpenAsync(cancellationToken);

            await connection.ExecuteAsync(new CommandDefinition(
                "PRAGMA journal_mode=WAL;",
                cancellationToken: cancellationToken));

            await connection.ExecuteAsync(new CommandDefinition(
                "PRAGMA busy_timeout=10000;",
                cancellationToken: cancellationToken));

            await connection.ExecuteAsync(new CommandDefinition(SchemaSql, cancellationToken: cancellationToken));
            await SeedDefaultsAsync(connection, cancellationToken);
        }

        private static async Task SeedDefaultsAsync(SqliteConnection connection, CancellationToken cancellationToken)
        {
            await InsertSettingAsync(connection, "DownloadDirectory", "%USERPROFILE%\\Downloads\\VeloFetch", "Default download folder", cancellationToken);
            await InsertSettingAsync(connection, "MaxConcurrentDownloads", "2", "Maximum concurrent downloads", cancellationToken);
            await InsertSettingAsync(connection, "SpeedLimit", "0", "Download speed limit in bytes per second", cancellationToken);
            await InsertSettingAsync(connection, "Theme", "Dark", "Application theme", cancellationToken);
            await InsertSettingAsync(connection, "Language", "en", "Application language", cancellationToken);
            await InsertSettingAsync(connection, "AutoUpdateYtDlp", "True", "Automatically update yt-dlp", cancellationToken);
        }

        private static Task InsertSettingAsync(
            SqliteConnection connection,
            string key,
            string value,
            string description,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                INSERT OR IGNORE INTO ApplicationSettings (SettingKey, SettingValue, Description, UpdatedAt)
                VALUES (@Key, @Value, @Description, datetime('now'));";

            return connection.ExecuteAsync(new CommandDefinition(
                sql,
                new { Key = key, Value = value, Description = description },
                cancellationToken: cancellationToken));
        }

        private const string SchemaSql = @"
CREATE TABLE IF NOT EXISTS ApplicationLogs (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    LogLevel TEXT NOT NULL,
    Message TEXT NOT NULL,
    Exception TEXT NULL,
    Source TEXT NOT NULL,
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS DownloadJobs (
    Id TEXT PRIMARY KEY,
    Title TEXT NOT NULL,
    Url TEXT NOT NULL,
    FormatId TEXT NULL,
    Resolution TEXT NULL,
    FilePath TEXT NULL,
    Status TEXT NOT NULL,
    TotalSize INTEGER NOT NULL DEFAULT 0,
    DownloadedSize INTEGER NOT NULL DEFAULT 0,
    Speed TEXT NULL,
    ErrorMessage TEXT NULL,
    CreatedAt TEXT NOT NULL,
    FinishedAt TEXT NULL
);

CREATE INDEX IF NOT EXISTS IX_DownloadJobs_Status_CreatedAt
    ON DownloadJobs (Status, CreatedAt);

CREATE TABLE IF NOT EXISTS ApplicationSettings (
    SettingKey TEXT PRIMARY KEY,
    SettingValue TEXT NOT NULL,
    Description TEXT NULL,
    UpdatedAt TEXT NOT NULL
);";
    }
}
