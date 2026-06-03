using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using VeloFetch.Core.Entities;
using VeloFetch.Core.Interfaces;

namespace VeloFetch.Infrastructure.Database
{
    public class SqlServerHistoryRepository : IDownloadJobRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;

        static SqlServerHistoryRepository()
        {
            SqlMapper.AddTypeHandler(new DownloadStatusTypeHandler());
        }

        public SqlServerHistoryRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        }

        public async Task<DownloadJob?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);

            var parameters = new DynamicParameters();
            parameters.Add("@Id", id);

            var command = new CommandDefinition(
                StoredProcedures.GetDownloadJobById,
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken
            );

            return await connection.QueryFirstOrDefaultAsync<DownloadJob>(command);
        }

        public async Task<IEnumerable<DownloadJob>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);

            var command = new CommandDefinition(
                StoredProcedures.GetAllDownloadJobs,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken
            );

            return await connection.QueryAsync<DownloadJob>(command);
        }

        public async Task<IEnumerable<DownloadJob>> GetActiveJobsAsync(CancellationToken cancellationToken = default)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);

            var command = new CommandDefinition(
                StoredProcedures.GetActiveDownloadJobs,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken
            );

            return await connection.QueryAsync<DownloadJob>(command);
        }

        public async Task AddAsync(DownloadJob job, CancellationToken cancellationToken = default)
        {
            if (job == null) throw new ArgumentNullException(nameof(job));

            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);

            var parameters = new DynamicParameters();
            parameters.Add("@Id", job.Id);
            parameters.Add("@Title", job.Title);
            parameters.Add("@Url", job.Url);
            parameters.Add("@FormatId", job.FormatId);
            parameters.Add("@Resolution", job.Resolution);
            parameters.Add("@FilePath", job.FilePath);
            parameters.Add("@Status", job.Status.ToString());
            parameters.Add("@TotalSize", job.TotalSize);
            parameters.Add("@DownloadedSize", job.DownloadedSize);
            parameters.Add("@Speed", job.Speed);
            parameters.Add("@ErrorMessage", job.ErrorMessage);
            parameters.Add("@CreatedAt", job.CreatedAt);
            parameters.Add("@FinishedAt", job.FinishedAt);

            var command = new CommandDefinition(
                StoredProcedures.AddDownloadJob,
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken
            );

            await connection.ExecuteAsync(command);
        }

        public async Task UpdateAsync(DownloadJob job, CancellationToken cancellationToken = default)
        {
            if (job == null) throw new ArgumentNullException(nameof(job));

            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);

            var parameters = new DynamicParameters();
            parameters.Add("@Id", job.Id);
            parameters.Add("@Title", job.Title);
            parameters.Add("@Url", job.Url);
            parameters.Add("@FormatId", job.FormatId);
            parameters.Add("@Resolution", job.Resolution);
            parameters.Add("@FilePath", job.FilePath);
            parameters.Add("@Status", job.Status.ToString());
            parameters.Add("@TotalSize", job.TotalSize);
            parameters.Add("@DownloadedSize", job.DownloadedSize);
            parameters.Add("@Speed", job.Speed);
            parameters.Add("@ErrorMessage", job.ErrorMessage);
            parameters.Add("@FinishedAt", job.FinishedAt);

            var command = new CommandDefinition(
                StoredProcedures.UpdateDownloadJob,
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken
            );

            await connection.ExecuteAsync(command);
        }

        public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken);

            var parameters = new DynamicParameters();
            parameters.Add("@Id", id);

            var command = new CommandDefinition(
                StoredProcedures.DeleteDownloadJob,
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken
            );

            await connection.ExecuteAsync(command);
        }
    }
}
