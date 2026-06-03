using System;
using System.Collections.Generic;
using System.Linq;

namespace VeloFetch.Core.Models
{
    public sealed class DownloadToolHealth
    {
        public string Name { get; init; } = string.Empty;
        public bool IsAvailable { get; init; }
        public string Version { get; init; } = string.Empty;
        public string Path { get; init; } = string.Empty;
        public string Details { get; init; } = string.Empty;

        public string StatusText => IsAvailable ? "Ready" : "Missing";

        public string DisplayDetails
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Version) && !string.IsNullOrWhiteSpace(Path))
                {
                    return $"{Version} - {Path}";
                }

                if (!string.IsNullOrWhiteSpace(Path))
                {
                    return Path;
                }

                return string.IsNullOrWhiteSpace(Details) ? "Not found" : Details;
            }
        }
    }

    public sealed class DownloadEngineHealth
    {
        public DateTime CheckedAt { get; init; } = DateTime.Now;
        public IReadOnlyList<DownloadToolHealth> Tools { get; init; } = Array.Empty<DownloadToolHealth>();
        public bool IsReady => Tools.Count > 0 && Tools.All(tool => tool.IsAvailable);
        public string Summary => IsReady ? "Download tools are ready." : "Some download tools need attention.";
    }
}
