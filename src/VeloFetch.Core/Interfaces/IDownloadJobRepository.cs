using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VeloFetch.Core.Entities;

namespace VeloFetch.Core.Interfaces
{
    public interface IDownloadJobRepository
    {
        Task<DownloadJob?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
        Task<IEnumerable<DownloadJob>> GetAllAsync(CancellationToken cancellationToken = default);
        Task<IEnumerable<DownloadJob>> GetActiveJobsAsync(CancellationToken cancellationToken = default);
        Task AddAsync(DownloadJob job, CancellationToken cancellationToken = default);
        Task UpdateAsync(DownloadJob job, CancellationToken cancellationToken = default);
        Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    }
}
