using System;
using System.Threading;
using System.Threading.Tasks;
using VeloFetch.Core.Entities;
using VeloFetch.Core.Models;

namespace VeloFetch.Core.Interfaces
{
    public interface IDownloadEngine
    {
        Task<VideoMetadata> AnalyzeUrlAsync(string url, CancellationToken cancellationToken);

        Task DownloadAsync(
            DownloadJob job,
            IProgress<DownloadProgressReport> progress,
            CancellationToken cancellationToken);

        Task UpdateEngineAsync(IProgress<string> progressLog);

        Task<DownloadEngineHealth> GetHealthAsync(CancellationToken cancellationToken);

        Task<DownloadEngineHealth> PrepareToolsAsync(CancellationToken cancellationToken);
    }

    public class DownloadProgressReport
    {
        public long DownloadedBytes { get; set; }
        public long TotalBytes { get; set; }
        public string Speed { get; set; } = string.Empty;
        public string Eta { get; set; } = string.Empty;
    }
}
