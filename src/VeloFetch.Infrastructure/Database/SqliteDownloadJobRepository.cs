using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using VeloFetch.Core.Entities;
using VeloFetch.Core.Interfaces;

namespace VeloFetch.Infrastructure.Database
{
    public sealed class SqliteDownloadJobRepository : IDownloadJobRepository
    {
        private readonly ISqliteConnectionFactory _connectionFactory;

        static SqliteDownloadJobRepository()
        {
            SqlMapper.AddTypeHandler(new DownloadStatusTypeHandler());
        }

        public SqliteDownloadJobRepository(ISqliteConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        }

        public async Task<DownloadJob?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);
            const string sql = "SELECT * FROM DownloadJobs WHERE Id = @Id LIMIT 1;";
            var row = await connection.QueryFirstOrDefaultAsync<DownloadJobRow>(new CommandDefinition(
                sql,
                new { Id = id.ToString() },
                cancellationToken: cancellationToken));

            return row?.ToEntity();
        }

        public async Task<IEnumerable<DownloadJob>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);
            const string sql = "SELECT * FROM DownloadJobs ORDER BY CreatedAt DESC;";
            var rows = await connection.QueryAsync<DownloadJobRow>(new CommandDefinition(sql, cancellationToken: cancellationToken));
            return rows.Select(row => row.ToEntity()).ToList();
        }

        public async Task<IEnumerable<DownloadJob>> GetActiveJobsAsync(CancellationToken cancellationToken = default)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);
            const string sql = @"
                SELECT * FROM DownloadJobs
                WHERE Status IN ('Pending', 'Downloading', 'Paused')
                ORDER BY CreatedAt ASC;";
            var rows = await connection.QueryAsync<DownloadJobRow>(new CommandDefinition(sql, cancellationToken: cancellationToken));
            return rows.Select(row => row.ToEntity()).ToList();
        }

        public async Task AddAsync(DownloadJob job, CancellationToken cancellationToken = default)
        {
            if (job == null) throw new ArgumentNullException(nameof(job));

            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);
            const string sql = @"
                INSERT INTO DownloadJobs (
                    Id, Title, Url, FormatId, Resolution, FilePath, Status,
                    TotalSize, DownloadedSize, Speed, ErrorMessage, CreatedAt, FinishedAt)
                VALUES (
                    @Id, @Title, @Url, @FormatId, @Resolution, @FilePath, @Status,
                    @TotalSize, @DownloadedSize, @Speed, @ErrorMessage, @CreatedAt, @FinishedAt);";

            await connection.ExecuteAsync(new CommandDefinition(sql, ToParameters(job, includeCreatedAt: true), cancellationToken: cancellationToken));
        }

        public async Task UpdateAsync(DownloadJob job, CancellationToken cancellationToken = default)
        {
            if (job == null) throw new ArgumentNullException(nameof(job));

            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);
            const string sql = @"
                UPDATE DownloadJobs SET
                    Title = @Title,
                    Url = @Url,
                    FormatId = @FormatId,
                    Resolution = @Resolution,
                    FilePath = @FilePath,
                    Status = @Status,
                    TotalSize = @TotalSize,
                    DownloadedSize = @DownloadedSize,
                    Speed = @Speed,
                    ErrorMessage = @ErrorMessage,
                    FinishedAt = @FinishedAt
                WHERE Id = @Id;";

            await connection.ExecuteAsync(new CommandDefinition(sql, ToParameters(job, includeCreatedAt: false), cancellationToken: cancellationToken));
        }

        public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);
            const string sql = "DELETE FROM DownloadJobs WHERE Id = @Id;";
            await connection.ExecuteAsync(new CommandDefinition(sql, new { Id = id.ToString() }, cancellationToken: cancellationToken));
        }

        private static object ToParameters(DownloadJob job, bool includeCreatedAt)
        {
            var common = new
            {
                Id = job.Id.ToString(),
                job.Title,
                job.Url,
                job.FormatId,
                job.Resolution,
                job.FilePath,
                Status = job.Status.ToString(),
                job.TotalSize,
                job.DownloadedSize,
                job.Speed,
                job.ErrorMessage,
                FinishedAt = FormatDateTime(job.FinishedAt)
            };

            if (!includeCreatedAt)
            {
                return common;
            }

            return new
            {
                common.Id,
                common.Title,
                common.Url,
                common.FormatId,
                common.Resolution,
                common.FilePath,
                common.Status,
                common.TotalSize,
                common.DownloadedSize,
                common.Speed,
                common.ErrorMessage,
                CreatedAt = FormatDateTime(job.CreatedAt) ?? FormatDateTime(DateTime.Now),
                common.FinishedAt
            };
        }

        private static string? FormatDateTime(DateTime? value)
        {
            return value?.ToString("O", CultureInfo.InvariantCulture);
        }

        private static DateTime ParseDateTime(string? value, DateTime fallback)
        {
            return DateTime.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var parsed)
                ? parsed
                : fallback;
        }

        private static DateTime? ParseNullableDateTime(string? value)
        {
            return DateTime.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var parsed)
                ? parsed
                : null;
        }

        private sealed class DownloadJobRow
        {
            public string Id { get; set; } = string.Empty;
            public string Title { get; set; } = string.Empty;
            public string Url { get; set; } = string.Empty;
            public string? FormatId { get; set; }
            public string? Resolution { get; set; }
            public string? FilePath { get; set; }
            public string Status { get; set; } = DownloadStatus.Pending.ToString();
            public long TotalSize { get; set; }
            public long DownloadedSize { get; set; }
            public string? Speed { get; set; }
            public string? ErrorMessage { get; set; }
            public string? CreatedAt { get; set; }
            public string? FinishedAt { get; set; }

            public DownloadJob ToEntity()
            {
                return new DownloadJob
                {
                    Id = Guid.TryParse(Id, out var parsedId) ? parsedId : Guid.NewGuid(),
                    Title = Title,
                    Url = Url,
                    FormatId = FormatId,
                    Resolution = Resolution,
                    FilePath = FilePath,
                    Status = Enum.TryParse(Status, ignoreCase: true, out DownloadStatus parsedStatus)
                        ? parsedStatus
                        : DownloadStatus.Pending,
                    TotalSize = TotalSize,
                    DownloadedSize = DownloadedSize,
                    Speed = Speed,
                    ErrorMessage = ErrorMessage,
                    CreatedAt = ParseDateTime(CreatedAt, DateTime.Now),
                    FinishedAt = ParseNullableDateTime(FinishedAt)
                };
            }
        }
    }
}
