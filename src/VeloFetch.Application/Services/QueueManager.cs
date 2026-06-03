using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VeloFetch.Core.Entities;
using VeloFetch.Core.Interfaces;
using VeloFetch.Core.Models;

namespace VeloFetch.Application.Services
{
    public class QueueManager
    {
        private readonly IDownloadEngine _downloadEngine;
        private readonly IDownloadJobRepository _downloadJobRepository;
        private readonly SettingsManager _settingsManager;

        private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _activeCancellations = new();
        private readonly ConcurrentDictionary<Guid, DownloadStatus> _cancellationTargets = new();
        private readonly SemaphoreSlim _queueSemaphore = new(1, 1);
        private bool _isQueueRunning = false;

        public event Action<DownloadJob>? JobProgressUpdated;
        public event Action<DownloadJob>? JobStatusChanged;

        public QueueManager(
            IDownloadEngine downloadEngine,
            IDownloadJobRepository downloadJobRepository,
            SettingsManager settingsManager)
        {
            _downloadEngine = downloadEngine;
            _downloadJobRepository = downloadJobRepository;
            _settingsManager = settingsManager;
        }

        public async Task<DownloadJob> AddJobAsync(
            string url,
            FormatOption format,
            string title,
            string? fileName = null,
            string? downloadDirectory = null)
        {
            var downloadDir = string.IsNullOrWhiteSpace(downloadDirectory)
                ? await _settingsManager.GetDownloadDirectoryAsync()
                : downloadDirectory;

            if (!Directory.Exists(downloadDir))
            {
                Directory.CreateDirectory(downloadDir);
            }

            // Generate clean filename
            var cleanTitle = string.Join("_", title.Split(Path.GetInvalidFileNameChars()));
            var extension = string.IsNullOrEmpty(format.Extension) ? "mp4" : format.Extension;
            var formatSelector = BuildFormatSelector(format);
            var safeFileName = string.IsNullOrWhiteSpace(fileName)
                ? cleanTitle
                : string.Join("_", fileName.Split(Path.GetInvalidFileNameChars())).Trim();

            if (string.IsNullOrWhiteSpace(safeFileName))
            {
                safeFileName = cleanTitle;
            }

            if (!safeFileName.EndsWith($".{extension}", StringComparison.OrdinalIgnoreCase))
            {
                safeFileName = $"{safeFileName}.{extension}";
            }

            var filePath = Path.Combine(downloadDir, safeFileName);

            var job = new DownloadJob
            {
                Title = title,
                Url = url,
                FormatId = formatSelector,
                Resolution = format.Resolution,
                FilePath = filePath,
                Status = DownloadStatus.Pending,
                TotalSize = format.FileSize ?? 0,
                DownloadedSize = 0,
                CreatedAt = DateTime.Now
            };

            await _downloadJobRepository.AddAsync(job);
            JobStatusChanged?.Invoke(job);

            await StartQueueAsync();

            return job;
        }

        private static string BuildFormatSelector(FormatOption format)
        {
            if (string.IsNullOrWhiteSpace(format.FormatId))
            {
                return "bestvideo+bestaudio/best";
            }

            if (format.IsVideo && !format.IsAudio)
            {
                return string.Equals(format.Extension, "mp4", StringComparison.OrdinalIgnoreCase)
                    ? $"{format.FormatId}+bestaudio[ext=m4a]/best[ext=mp4]/best"
                    : $"{format.FormatId}+bestaudio/best";
            }

            return format.FormatId;
        }

        public async Task StartQueueAsync()
        {
            await _queueSemaphore.WaitAsync();
            try
            {
                _isQueueRunning = true;
            }
            finally
            {
                _queueSemaphore.Release();
            }
            _ = ProcessQueueAsync();
        }

        public async Task StopQueueAsync()
        {
            Guid[] activeJobIds;

            await _queueSemaphore.WaitAsync();
            try
            {
                _isQueueRunning = false;
                activeJobIds = _activeCancellations.Keys.ToArray();
            }
            finally
            {
                _queueSemaphore.Release();
            }

            foreach (var jobId in activeJobIds)
            {
                await CancelJobAsync(jobId);
            }
        }

        private async Task ProcessQueueAsync()
        {
            await _queueSemaphore.WaitAsync();
            try
            {
                if (!_isQueueRunning) return;
            }
            finally
            {
                _queueSemaphore.Release();
            }

            var maxConcurrent = Math.Max(1, await _settingsManager.GetMaxConcurrentDownloadsAsync());

            while (true)
            {
                // Count current active running downloads
                var runningCount = _activeCancellations.Count;
                if (runningCount >= maxConcurrent) break;

                // Fetch next pending job from database
                var activeJobs = await _downloadJobRepository.GetActiveJobsAsync();
                var nextJob = activeJobs.FirstOrDefault(j =>
                    j.Status == DownloadStatus.Pending &&
                    !_activeCancellations.ContainsKey(j.Id));

                if (nextJob == null) break; // No more jobs to process

                // Start downloading
                _ = DownloadJobInternalAsync(nextJob);
            }
        }

        private async Task DownloadJobInternalAsync(DownloadJob job)
        {
            var cts = new CancellationTokenSource();
            if (!_activeCancellations.TryAdd(job.Id, cts))
            {
                return; // Job is already running
            }

            if (TryCompleteFromExistingFile(job))
            {
                await _downloadJobRepository.UpdateAsync(job);
                _activeCancellations.TryRemove(job.Id, out _);
                cts.Dispose();
                JobStatusChanged?.Invoke(job);
                _ = ProcessQueueAsync();
                return;
            }

            job.Status = DownloadStatus.Downloading;
            await _downloadJobRepository.UpdateAsync(job);
            JobStatusChanged?.Invoke(job);

            try
            {
                var progressReporter = new Progress<DownloadProgressReport>(report =>
                {
                    if (report.TotalBytes > 0)
                    {
                        job.TotalSize = report.TotalBytes;
                    }

                    job.DownloadedSize = Math.Max(0, report.DownloadedBytes);
                    if (!string.IsNullOrWhiteSpace(report.Speed))
                    {
                        job.Speed = report.Speed;
                    }

                    // Simple progress trigger
                    JobProgressUpdated?.Invoke(job);
                });

                await _downloadEngine.DownloadAsync(job, progressReporter, cts.Token);

                // Success
                MarkCompleted(job);
                await _downloadJobRepository.UpdateAsync(job);
            }
            catch (OperationCanceledException)
            {
                if (!TryCompleteFromExistingFile(job))
                {
                    job.Status = _cancellationTargets.TryRemove(job.Id, out var targetStatus)
                        ? targetStatus
                        : DownloadStatus.Paused;
                    job.Speed = "0 KB/s";
                    if (job.Status == DownloadStatus.Cancelled)
                    {
                        job.FinishedAt = DateTime.Now;
                    }
                }
                await _downloadJobRepository.UpdateAsync(job);
            }
            catch (Exception ex)
            {
                job.Status = DownloadStatus.Failed;
                job.Speed = "0 KB/s";
                job.ErrorMessage = ex.Message;
                job.FinishedAt = DateTime.Now;
                await _downloadJobRepository.UpdateAsync(job);
            }
            finally
            {
                _activeCancellations.TryRemove(job.Id, out _);
                _cancellationTargets.TryRemove(job.Id, out _);
                cts.Dispose();
                JobStatusChanged?.Invoke(job);

                // Process next item in queue
                _ = ProcessQueueAsync();
            }
        }

        public async Task PauseJobAsync(Guid jobId)
        {
            if (_activeCancellations.TryGetValue(jobId, out var cts))
            {
                _cancellationTargets[jobId] = DownloadStatus.Paused;
                cts.Cancel();
            }
            else
            {
                var job = await _downloadJobRepository.GetByIdAsync(jobId);
                if (job != null && job.Status == DownloadStatus.Pending)
                {
                    job.Status = DownloadStatus.Paused;
                    await _downloadJobRepository.UpdateAsync(job);
                    JobStatusChanged?.Invoke(job);
                }
            }
        }

        public async Task ResumeJobAsync(Guid jobId)
        {
            var job = await _downloadJobRepository.GetByIdAsync(jobId);
            if (job != null && (job.Status == DownloadStatus.Paused || job.Status == DownloadStatus.Failed || job.Status == DownloadStatus.Cancelled))
            {
                if (TryCompleteFromExistingFile(job))
                {
                    await _downloadJobRepository.UpdateAsync(job);
                    JobStatusChanged?.Invoke(job);
                    return;
                }

                job.Status = DownloadStatus.Pending;
                job.ErrorMessage = null;
                job.FinishedAt = null;
                await _downloadJobRepository.UpdateAsync(job);
                JobStatusChanged?.Invoke(job);
                await StartQueueAsync();
            }
        }

        public async Task CancelJobAsync(Guid jobId)
        {
            if (_activeCancellations.TryGetValue(jobId, out var cts))
            {
                _cancellationTargets[jobId] = DownloadStatus.Cancelled;
                cts.Cancel();
            }

            var job = await _downloadJobRepository.GetByIdAsync(jobId);
            if (job != null)
            {
                if (!_activeCancellations.ContainsKey(jobId) && TryCompleteFromExistingFile(job))
                {
                    await _downloadJobRepository.UpdateAsync(job);
                    JobStatusChanged?.Invoke(job);
                    return;
                }

                job.Status = DownloadStatus.Cancelled;
                job.Speed = "0 KB/s";
                job.FinishedAt = DateTime.Now;
                await _downloadJobRepository.UpdateAsync(job);
                JobStatusChanged?.Invoke(job);
            }
        }

        private static bool TryCompleteFromExistingFile(DownloadJob job)
        {
            var completedPath = ResolveCompletedOutputFile(job.FilePath);
            if (string.IsNullOrWhiteSpace(completedPath))
            {
                return false;
            }

            job.FilePath = completedPath;
            MarkCompleted(job);
            return true;
        }

        private static void MarkCompleted(DownloadJob job)
        {
            var fileLength = TryGetFileLength(job.FilePath);
            if (fileLength > 0)
            {
                job.TotalSize = Math.Max(job.TotalSize, fileLength);
            }

            if (job.TotalSize <= 0)
            {
                job.TotalSize = Math.Max(job.DownloadedSize, 1);
            }

            job.DownloadedSize = job.TotalSize;
            job.Status = DownloadStatus.Completed;
            job.Speed = "0 KB/s";
            job.ErrorMessage = null;
            job.FinishedAt = DateTime.Now;
        }

        private static string? ResolveCompletedOutputFile(string? expectedPath)
        {
            if (string.IsNullOrWhiteSpace(expectedPath))
            {
                return null;
            }

            if (IsCompletedOutputFile(expectedPath))
            {
                return expectedPath;
            }

            var directory = Path.GetDirectoryName(expectedPath);
            var baseName = Path.GetFileNameWithoutExtension(expectedPath);
            if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(baseName) || !Directory.Exists(directory))
            {
                return null;
            }

            return Directory
                .EnumerateFiles(directory, $"{baseName}.*", SearchOption.TopDirectoryOnly)
                .Where(IsCompletedOutputFile)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
        }

        private static bool IsCompletedOutputFile(string path)
        {
            if (!File.Exists(path))
            {
                return false;
            }

            var fileName = Path.GetFileName(path);
            if (fileName.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ||
                fileName.EndsWith(".ytdl", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(fileName, @"\.f\d+\.", RegexOptions.IgnoreCase))
            {
                return false;
            }

            return TryGetFileLength(path) > 0;
        }

        private static long TryGetFileLength(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return 0;
            }

            try
            {
                return File.Exists(path) ? new FileInfo(path).Length : 0;
            }
            catch
            {
                return 0;
            }
        }
    }
}
