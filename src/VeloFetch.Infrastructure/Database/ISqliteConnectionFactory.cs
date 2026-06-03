using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace VeloFetch.Infrastructure.Database
{
    public interface ISqliteConnectionFactory
    {
        Task<SqliteConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default);
    }
}
