using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace VeloFetch.Infrastructure.Database
{
    public sealed class SqlConnectionFactory : IDbConnectionFactory
    {
        private readonly DatabaseOptions _options;

        public SqlConnectionFactory(DatabaseOptions options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (string.IsNullOrEmpty(options.ConnectionString))
                throw new ArgumentException("ConnectionString is not set in DatabaseOptions.", nameof(options));

            _options = options;
        }

        public async Task<SqlConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var connection = new SqlConnection(_options.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
    }
}
