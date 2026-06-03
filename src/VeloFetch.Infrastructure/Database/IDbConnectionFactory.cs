using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace VeloFetch.Infrastructure.Database
{
    public interface IDbConnectionFactory
    {
        Task<SqlConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default);
    }
}
