using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace VeloFetch.Infrastructure.Database
{
    public sealed class SqliteConnectionFactory : ISqliteConnectionFactory
    {
        private readonly DatabaseOptions _options;

        public SqliteConnectionFactory(DatabaseOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            if (string.IsNullOrWhiteSpace(_options.ConnectionString))
            {
                throw new ArgumentException("ConnectionString is not set in DatabaseOptions.", nameof(options));
            }
        }

        public async Task<SqliteConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var connection = new SqliteConnection(_options.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
    }
}
