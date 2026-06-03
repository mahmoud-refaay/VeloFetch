using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VeloFetch.Core.Entities;
using VeloFetch.Core.Interfaces;
using VeloFetch.Core.Models;

namespace VeloFetch.Infrastructure.Downloader
{
    public class YtDlpDownloadEngine : IDownloadEngine
    {
        private static readonly Regex ProgressRegex = new Regex(
            @"^\[download\]\s+(?<percent>[\d\.]+)%\s+of\s+~?(?<size>[\d\.]+)(?<unit>KiB|MiB|GiB|B)(?:\s+at\s+(?<speed>[\d\.]+|Unknown\s+speed)\s*(?<speedUnit>KiB|MiB|GiB|B)?/s)?(?:\s+ETA\s+(?<eta>[\d\:]+))?",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex PercentOnlyRegex = new Regex(
            @"^\[download\]\s+(?<percent>[\d\.]+)%",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly SemaphoreSlim YtDlpProvisionLock = new SemaphoreSlim(1, 1);
        private static readonly SemaphoreSlim FfmpegProvisionLock = new SemaphoreSlim(1, 1);

        public async Task<VideoMetadata> AnalyzeUrlAsync(string url, CancellationToken cancellationToken)
        {
            var ytDlpPath = await EnsureYtDlpAvailableAsync(cancellationToken);

            var startInfo = new ProcessStartInfo
            {
                FileName = ytDlpPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            startInfo.ArgumentList.Add("--dump-json");
            startInfo.ArgumentList.Add("--no-playlist");
            startInfo.ArgumentList.Add(url);

            using var process = new Process { StartInfo = startInfo };
            var outputBuilder = new StringBuilder();
            var errorBuilder = new StringBuilder();

            process.Start();

            using var registration = cancellationToken.Register(() =>
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(true);
                    }
                }
                catch { }
            });

            // Read output streams asynchronously to avoid deadlocks
            var readOutputTask = Task.Run(async () =>
            {
                string? line;
                while ((line = await process.StandardOutput.ReadLineAsync(cancellationToken)) != null)
                {
                    outputBuilder.AppendLine(line);
                }
            }, cancellationToken);

            var readErrorTask = Task.Run(async () =>
            {
                string? line;
                while ((line = await process.StandardError.ReadLineAsync(cancellationToken)) != null)
                {
                    errorBuilder.AppendLine(line);
                }
            }, cancellationToken);

            await Task.WhenAll(readOutputTask, readErrorTask);
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                throw new Exception($"Failed to analyze URL: {errorBuilder}");
            }

            return ParseMetadataJson(outputBuilder.ToString(), url);
        }

        public async Task DownloadAsync(
            DownloadJob job,
            IProgress<DownloadProgressReport> progress,
            CancellationToken cancellationToken)
        {
            var ytDlpPath = await EnsureYtDlpAvailableAsync(cancellationToken);
            var requiresFfmpegMerge = RequiresFfmpegMerge(job.FormatId);
            var ffmpegLocation = requiresFfmpegMerge
                ? await EnsureFfmpegAvailableAsync(cancellationToken)
                : GetFfmpegLocation();

            var startInfo = new ProcessStartInfo
            {
                FileName = ytDlpPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            startInfo.ArgumentList.Add("--newline");
            startInfo.ArgumentList.Add("--no-colors");
            startInfo.ArgumentList.Add("--progress");
            startInfo.ArgumentList.Add("--ignore-config");
            startInfo.ArgumentList.Add("--no-playlist");
            startInfo.ArgumentList.Add("--no-keep-video");

            if (!string.IsNullOrEmpty(job.FormatId))
            {
                startInfo.ArgumentList.Add("-f");
                startInfo.ArgumentList.Add(job.FormatId);
            }
            else
            {
                startInfo.ArgumentList.Add("-f");
                startInfo.ArgumentList.Add("bestvideo+bestaudio/best");
            }

            if (!string.IsNullOrEmpty(job.FilePath))
            {
                startInfo.ArgumentList.Add("-o");
                startInfo.ArgumentList.Add(job.FilePath);
            }

            if (!string.IsNullOrEmpty(ffmpegLocation))
            {
                startInfo.ArgumentList.Add("--ffmpeg-location");
                startInfo.ArgumentList.Add(ffmpegLocation);
            }

            if (requiresFfmpegMerge)
            {
                startInfo.ArgumentList.Add("--merge-output-format");
                startInfo.ArgumentList.Add(GetMergeOutputFormat(job.FilePath));
            }

            startInfo.ArgumentList.Add(job.Url);

            using var process = new Process { StartInfo = startInfo };
            process.Start();

            // Handle cancellation
            using var registration = cancellationToken.Register(() =>
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(true); // Terminate process and children
                    }
                }
                catch { }
            });

            var errorBuilder = new StringBuilder();
            var readErrorTask = Task.Run(async () =>
            {
                string? errorLine;
                while ((errorLine = await process.StandardError.ReadLineAsync(cancellationToken)) != null)
                {
                    errorBuilder.AppendLine(errorLine);
                }
            }, cancellationToken);

            using var reader = process.StandardOutput;
            string? line;
            long completedPartsBytes = 0;
            long currentPartTotalBytes = 0;

            bool IsMergingOrProcessing(string l)
            {
                if (string.IsNullOrWhiteSpace(l)) return false;
                return l.Contains("[Merger]", StringComparison.OrdinalIgnoreCase)
                    || l.Contains("[VideoConvert", StringComparison.OrdinalIgnoreCase)
                    || l.Contains("[ExtractAudio]", StringComparison.OrdinalIgnoreCase)
                    || (l.Contains("[ffmpeg]", StringComparison.OrdinalIgnoreCase) && l.Contains("Merge", StringComparison.OrdinalIgnoreCase));
            }

            while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
            {
                if (line.StartsWith("[download] Destination:", StringComparison.OrdinalIgnoreCase))
                {
                    if (currentPartTotalBytes > 0)
                    {
                        completedPartsBytes += currentPartTotalBytes;
                        currentPartTotalBytes = 0;
                    }
                }

                if (TryParseProgressLine(line, job.TotalSize, out var report))
                {
                    currentPartTotalBytes = report.TotalBytes;

                    if (completedPartsBytes > 0)
                    {
                        report.TotalBytes = completedPartsBytes + report.TotalBytes;
                        report.DownloadedBytes = completedPartsBytes + report.DownloadedBytes;
                    }

                    progress.Report(report);
                }
                else if (IsMergingOrProcessing(line))
                {
                    progress.Report(new DownloadProgressReport
                    {
                        TotalBytes = job.TotalSize > 0 ? job.TotalSize : (completedPartsBytes > 0 ? completedPartsBytes : job.DownloadedSize),
                        DownloadedBytes = job.TotalSize > 0 ? job.TotalSize : (completedPartsBytes > 0 ? completedPartsBytes : job.DownloadedSize),
                        Speed = "MERGING",
                        Eta = string.Empty
                    });
                }
            }

            await process.WaitForExitAsync(cancellationToken);
            await readErrorTask;

            if (process.ExitCode != 0 && !cancellationToken.IsCancellationRequested)
            {
                var error = NormalizeToolError(errorBuilder.ToString());
                throw new Exception($"Download failed with exit code {process.ExitCode}: {error}");
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                FinalizeOutput(job, requiresFfmpegMerge, ffmpegLocation);
            }
        }

        public async Task UpdateEngineAsync(IProgress<string> progressLog)
        {
            var ytDlpPath = GetYtDlpPath();
            if (!File.Exists(ytDlpPath))
            {
                progressLog.Report("Downloading latest yt-dlp.exe from GitHub...");
                await DownloadYtDlpBinaryAsync(CancellationToken.None);
                progressLog.Report("yt-dlp downloaded successfully!");
                return;
            }

            progressLog.Report("Checking for yt-dlp updates...");
            var startInfo = new ProcessStartInfo
            {
                FileName = ytDlpPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            startInfo.ArgumentList.Add("--update");

            using var process = new Process { StartInfo = startInfo };
            process.Start();

            var outputTask = Task.Run(async () =>
            {
                string? line;
                while ((line = await process.StandardOutput.ReadLineAsync()) != null)
                {
                    progressLog.Report(line);
                }
            });

            var errorTask = Task.Run(async () =>
            {
                string? line;
                while ((line = await process.StandardError.ReadLineAsync()) != null)
                {
                    progressLog.Report(line);
                }
            });

            await Task.WhenAll(outputTask, errorTask);
            await process.WaitForExitAsync();
            progressLog.Report($"Update completed. Exit code: {process.ExitCode}");
        }

        public async Task<DownloadEngineHealth> GetHealthAsync(CancellationToken cancellationToken)
        {
            var tools = new List<DownloadToolHealth>
            {
                await CheckToolAsync("yt-dlp", ResolveYtDlpExecutablePath(), "--version", cancellationToken),
                await CheckToolAsync("ffmpeg", ResolveFfmpegExecutablePath(), "-version", cancellationToken),
                await CheckToolAsync("ffprobe", ResolveFfprobeExecutablePath(), "-version", cancellationToken)
            };

            return new DownloadEngineHealth
            {
                CheckedAt = DateTime.Now,
                Tools = tools
            };
        }

        public async Task<DownloadEngineHealth> PrepareToolsAsync(CancellationToken cancellationToken)
        {
            await EnsureYtDlpAvailableAsync(cancellationToken);
            await EnsureFfmpegAvailableAsync(cancellationToken);
            return await GetHealthAsync(cancellationToken);
        }

        #region Helpers

        private string GetYtDlpPath()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var binariesDir = Path.Combine(baseDir, "Binaries");

            if (!Directory.Exists(binariesDir))
            {
                Directory.CreateDirectory(binariesDir);
            }

            var localPath = Path.Combine(binariesDir, "yt-dlp.exe");
            if (File.Exists(localPath)) return localPath;

            // Check standard base directory
            localPath = Path.Combine(baseDir, "yt-dlp.exe");
            if (File.Exists(localPath)) return localPath;

            return "yt-dlp.exe";
        }

        private string? ResolveYtDlpExecutablePath()
        {
            var path = GetYtDlpPath();
            if (File.Exists(path))
            {
                return path;
            }

            return FindOnPath("yt-dlp.exe") ?? FindOnPath("yt-dlp");
        }

        private async Task<string> EnsureYtDlpAvailableAsync(CancellationToken cancellationToken)
        {
            var ytDlpPath = GetYtDlpPath();
            if (File.Exists(ytDlpPath))
            {
                return ytDlpPath;
            }

            await YtDlpProvisionLock.WaitAsync(cancellationToken);
            try
            {
                ytDlpPath = GetYtDlpPath();
                if (File.Exists(ytDlpPath))
                {
                    return ytDlpPath;
                }

                try
                {
                    await DownloadYtDlpBinaryAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    throw new FileNotFoundException(
                        "yt-dlp binary was not found and could not be downloaded automatically. Check your internet connection or place `yt-dlp.exe` inside the `Binaries` folder.",
                        ex);
                }

                ytDlpPath = GetYtDlpPath();
                if (!File.Exists(ytDlpPath))
                {
                    throw new FileNotFoundException(
                        "yt-dlp binary download completed, but the file was not found in the expected `Binaries` folder.");
                }

                return ytDlpPath;
            }
            finally
            {
                YtDlpProvisionLock.Release();
            }
        }

        private string? GetFfmpegLocation()
        {
            var ffmpegPath = ResolveFfmpegExecutablePath();
            if (!string.IsNullOrWhiteSpace(ffmpegPath))
            {
                return Path.GetDirectoryName(ffmpegPath);
            }

            return null;
        }

        private string? ResolveFfmpegExecutablePath()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var binariesDir = Path.Combine(baseDir, "Binaries");
            if (Directory.Exists(binariesDir))
            {
                var localWindowsPath = Path.Combine(binariesDir, "ffmpeg.exe");
                if (File.Exists(localWindowsPath))
                {
                    return localWindowsPath;
                }

                var localUnixPath = Path.Combine(binariesDir, "ffmpeg");
                if (File.Exists(localUnixPath))
                {
                    return localUnixPath;
                }
            }

            return FindOnPath("ffmpeg.exe") ?? FindOnPath("ffmpeg");
        }

        private string? ResolveFfprobeExecutablePath()
        {
            var ffmpegLocation = GetFfmpegLocation();
            return GetFfprobePath(ffmpegLocation);
        }

        private static async Task<DownloadToolHealth> CheckToolAsync(
            string name,
            string? executablePath,
            string versionArgument,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(executablePath))
            {
                return new DownloadToolHealth
                {
                    Name = name,
                    IsAvailable = false,
                    Details = $"{name} was not found."
                };
            }

            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(8));

                var startInfo = new ProcessStartInfo
                {
                    FileName = executablePath,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                startInfo.ArgumentList.Add(versionArgument);

                using var process = new Process { StartInfo = startInfo };
                process.Start();

                var outputTask = process.StandardOutput.ReadToEndAsync(cts.Token);
                var errorTask = process.StandardError.ReadToEndAsync(cts.Token);
                await process.WaitForExitAsync(cts.Token);

                var output = await outputTask;
                var error = await errorTask;
                var version = ExtractFirstLine(output);

                return new DownloadToolHealth
                {
                    Name = name,
                    IsAvailable = process.ExitCode == 0,
                    Version = process.ExitCode == 0 ? version : string.Empty,
                    Path = executablePath,
                    Details = process.ExitCode == 0 ? string.Empty : ExtractFirstLine(error)
                };
            }
            catch (OperationCanceledException)
            {
                return new DownloadToolHealth
                {
                    Name = name,
                    IsAvailable = false,
                    Path = executablePath,
                    Details = "Version check timed out."
                };
            }
            catch (Exception ex)
            {
                return new DownloadToolHealth
                {
                    Name = name,
                    IsAvailable = false,
                    Path = executablePath,
                    Details = ex.Message
                };
            }
        }

        private static string ExtractFirstLine(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            return value
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault()
                ?.Trim() ?? string.Empty;
        }

        private async Task<string> EnsureFfmpegAvailableAsync(CancellationToken cancellationToken)
        {
            var ffmpegLocation = GetFfmpegLocation();
            if (!string.IsNullOrWhiteSpace(ffmpegLocation))
            {
                return ffmpegLocation;
            }

            await FfmpegProvisionLock.WaitAsync(cancellationToken);
            try
            {
                ffmpegLocation = GetFfmpegLocation();
                if (!string.IsNullOrWhiteSpace(ffmpegLocation))
                {
                    return ffmpegLocation;
                }

                try
                {
                    await DownloadFfmpegBinariesAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    throw new FileNotFoundException(
                        "FFmpeg is required to merge separate video and audio streams, but it was not found and could not be downloaded automatically. Place `ffmpeg.exe` and `ffprobe.exe` inside the `Binaries` folder and try again.",
                        ex);
                }

                ffmpegLocation = GetFfmpegLocation();
                if (string.IsNullOrWhiteSpace(ffmpegLocation))
                {
                    throw new FileNotFoundException(
                        "FFmpeg download completed, but `ffmpeg.exe` was not found in the expected `Binaries` folder.");
                }

                return ffmpegLocation;
            }
            finally
            {
                FfmpegProvisionLock.Release();
            }
        }

        private async Task DownloadFfmpegBinariesAsync(CancellationToken cancellationToken)
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var binariesDir = Path.Combine(baseDir, "Binaries");
            Directory.CreateDirectory(binariesDir);

            var tempRoot = Path.Combine(Path.GetTempPath(), $"VeloFetch-ffmpeg-{Guid.NewGuid():N}");
            var archivePath = Path.Combine(tempRoot, "ffmpeg.zip");
            Directory.CreateDirectory(tempRoot);

            try
            {
                using var client = new System.Net.Http.HttpClient();
                var responseBytes = await client.GetByteArrayAsync("https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip", cancellationToken);
                await File.WriteAllBytesAsync(archivePath, responseBytes, cancellationToken);

                var extractDir = Path.Combine(tempRoot, "extract");
                ZipFile.ExtractToDirectory(archivePath, extractDir);

                var ffmpegPath = Directory
                    .EnumerateFiles(extractDir, "ffmpeg.exe", SearchOption.AllDirectories)
                    .FirstOrDefault();
                if (string.IsNullOrWhiteSpace(ffmpegPath))
                {
                    throw new FileNotFoundException("Downloaded FFmpeg archive did not contain `ffmpeg.exe`.");
                }

                File.Copy(ffmpegPath, Path.Combine(binariesDir, "ffmpeg.exe"), overwrite: true);

                var ffprobePath = Directory
                    .EnumerateFiles(extractDir, "ffprobe.exe", SearchOption.AllDirectories)
                    .FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(ffprobePath))
                {
                    File.Copy(ffprobePath, Path.Combine(binariesDir, "ffprobe.exe"), overwrite: true);
                }
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempRoot))
                    {
                        Directory.Delete(tempRoot, recursive: true);
                    }
                }
                catch { }
            }
        }

        private async Task DownloadYtDlpBinaryAsync(CancellationToken cancellationToken)
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var binariesDir = Path.Combine(baseDir, "Binaries");
            if (!Directory.Exists(binariesDir))
            {
                Directory.CreateDirectory(binariesDir);
            }

            var destPath = Path.Combine(binariesDir, "yt-dlp.exe");
            using var client = new System.Net.Http.HttpClient();
            var responseBytes = await client.GetByteArrayAsync("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe", cancellationToken);
            await File.WriteAllBytesAsync(destPath, responseBytes, cancellationToken);
        }

        private static bool RequiresFfmpegMerge(string? formatSelector)
        {
            return !string.IsNullOrWhiteSpace(formatSelector)
                && formatSelector.Contains('+', StringComparison.Ordinal);
        }

        private static string GetMergeOutputFormat(string? filePath)
        {
            var extension = Path.GetExtension(filePath)?.TrimStart('.').ToLowerInvariant();
            return extension switch
            {
                "mp4" => "mp4",
                "mkv" => "mkv",
                "webm" => "webm",
                "flv" => "flv",
                "ogg" => "ogg",
                _ => "mp4"
            };
        }

        private static string? FindOnPath(string fileName)
        {
            var pathValue = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrWhiteSpace(pathValue))
            {
                return null;
            }

            foreach (var path in pathValue.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                try
                {
                    var candidate = Path.Combine(path.Trim(), fileName);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch { }
            }

            return null;
        }

        private void FinalizeOutput(DownloadJob job, bool shouldContainAudio, string? ffmpegLocation)
        {
            if (string.IsNullOrWhiteSpace(job.FilePath))
            {
                return;
            }

            var resolvedPath = ResolveOutputFile(job.FilePath);
            if (string.IsNullOrWhiteSpace(resolvedPath))
            {
                throw new FileNotFoundException(
                    "Download completed, but VeloFetch could not find the final output file. The temporary video/audio files may not have been merged correctly.",
                    job.FilePath);
            }

            job.FilePath = resolvedPath;

            if (shouldContainAudio && !HasAudioStream(resolvedPath, ffmpegLocation))
            {
                throw new InvalidOperationException(
                    "Download finished, but the final video does not contain an audio stream. VeloFetch rejected this output to avoid saving a silent video.");
            }
        }

        private static string? ResolveOutputFile(string expectedPath)
        {
            if (File.Exists(expectedPath))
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
                .Where(path => !path.EndsWith(".part", StringComparison.OrdinalIgnoreCase)
                    && !path.EndsWith(".ytdl", StringComparison.OrdinalIgnoreCase)
                    && !Regex.IsMatch(
                        Path.GetFileName(path),
                        $"^{Regex.Escape(baseName)}\\.f[^.]+\\.",
                        RegexOptions.IgnoreCase))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
        }

        private static bool HasAudioStream(string filePath, string? ffmpegLocation)
        {
            var ffprobePath = GetFfprobePath(ffmpegLocation);
            if (string.IsNullOrWhiteSpace(ffprobePath))
            {
                return true;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = ffprobePath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-select_streams");
            startInfo.ArgumentList.Add("a");
            startInfo.ArgumentList.Add("-show_entries");
            startInfo.ArgumentList.Add("stream=index");
            startInfo.ArgumentList.Add("-of");
            startInfo.ArgumentList.Add("csv=p=0");
            startInfo.ArgumentList.Add(filePath);

            using var process = new Process { StartInfo = startInfo };
            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            return process.ExitCode == 0 && !string.IsNullOrWhiteSpace(output);
        }

        private static string? GetFfprobePath(string? ffmpegLocation)
        {
            if (!string.IsNullOrWhiteSpace(ffmpegLocation))
            {
                var localWindowsPath = Path.Combine(ffmpegLocation, "ffprobe.exe");
                if (File.Exists(localWindowsPath))
                {
                    return localWindowsPath;
                }

                var localUnixPath = Path.Combine(ffmpegLocation, "ffprobe");
                if (File.Exists(localUnixPath))
                {
                    return localUnixPath;
                }
            }

            return FindOnPath("ffprobe.exe") ?? FindOnPath("ffprobe");
        }

        private VideoMetadata ParseMetadataJson(string json, string originalUrl)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var metadata = new VideoMetadata
            {
                Title = root.TryGetProperty("title", out var titleProp) ? titleProp.GetString() ?? "Unknown Title" : "Unknown Title",
                Url = root.TryGetProperty("webpage_url", out var urlProp) ? urlProp.GetString() ?? originalUrl : originalUrl,
                Uploader = root.TryGetProperty("uploader", out var uploaderProp) ? uploaderProp.GetString() ?? "Unknown Channel" : "Unknown Channel",
                Duration = root.TryGetProperty("duration", out var durProp) ? GetDoubleOrDefault(durProp) : 0.0,
                ThumbnailUrl = root.TryGetProperty("thumbnail", out var thumbProp) ? thumbProp.GetString() ?? string.Empty : string.Empty
            };

            // Parse Formats
            if (root.TryGetProperty("formats", out var formatsProp) && formatsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var fmt in formatsProp.EnumerateArray())
                {
                    var formatId = fmt.TryGetProperty("format_id", out var fid) ? fid.GetString() ?? string.Empty : string.Empty;
                    var ext = fmt.TryGetProperty("ext", out var ex) ? ex.GetString() ?? string.Empty : string.Empty;

                    var width = fmt.TryGetProperty("width", out var w) ? GetInt32OrDefault(w) : 0;
                    var height = fmt.TryGetProperty("height", out var h) ? GetInt32OrDefault(h) : 0;
                    var formatNote = fmt.TryGetProperty("format_note", out var fn) ? fn.GetString() ?? string.Empty : string.Empty;

                    string resolution = string.Empty;
                    if (width > 0 && height > 0)
                    {
                        resolution = $"{height}p";
                        if (!string.IsNullOrEmpty(formatNote))
                        {
                            resolution += $" ({formatNote})";
                        }
                    }
                    else if (!string.IsNullOrEmpty(formatNote))
                    {
                        resolution = formatNote;
                    }
                    else
                    {
                        resolution = "Audio only";
                    }

                    long? fileSize = null;
                    if (fmt.TryGetProperty("filesize", out var fs) && fs.ValueKind == JsonValueKind.Number)
                    {
                        fileSize = fs.GetInt64();
                    }
                    else if (fmt.TryGetProperty("filesize_approx", out var fsa) && fsa.ValueKind == JsonValueKind.Number)
                    {
                        fileSize = fsa.GetInt64();
                    }

                    double? bitrate = null;
                    if (fmt.TryGetProperty("tbr", out var tb) && tb.ValueKind == JsonValueKind.Number)
                    {
                        bitrate = tb.GetDouble();
                    }

                    var vcodec = fmt.TryGetProperty("vcodec", out var vc) ? vc.GetString() ?? "none" : "none";
                    var acodec = fmt.TryGetProperty("acodec", out var ac) ? ac.GetString() ?? "none" : "none";

                    bool isVideo = vcodec != "none" && !string.IsNullOrEmpty(vcodec);
                    bool isAudio = acodec != "none" && !string.IsNullOrEmpty(acodec);

                    // Estimate file size if it's null using bitrate and duration
                    if (fileSize == null && bitrate.HasValue && metadata.Duration > 0)
                    {
                        // bitrate is in kbps (kilobits per second)
                        // size in bytes = (bitrate * 1000 * duration) / 8
                        fileSize = (long)((bitrate.Value * 1000 * metadata.Duration) / 8);
                    }

                    // Only add formats that are usable
                    if (isAudio || isVideo)
                    {
                        metadata.Formats.Add(new FormatOption
                        {
                            FormatId = formatId,
                            Extension = ext,
                            Resolution = resolution,
                            FileSize = fileSize,
                            Bitrate = bitrate,
                            VideoCodec = vcodec,
                            AudioCodec = acodec,
                            IsVideo = isVideo,
                            IsAudio = isAudio
                        });
                    }
                }
            }

            return metadata;
        }

        private long ParseSizeToBytes(double value, string unit)
        {
            var u = unit.ToLowerInvariant();
            if (u.Contains("gib")) return (long)(value * 1024 * 1024 * 1024);
            if (u.Contains("mib")) return (long)(value * 1024 * 1024);
            if (u.Contains("kib")) return (long)(value * 1024);
            return (long)value;
        }

        private bool TryParseProgressLine(string line, long knownTotalBytes, out DownloadProgressReport report)
        {
            report = new DownloadProgressReport();

            var match = ProgressRegex.Match(line);
            if (match.Success)
            {
                var percent = double.Parse(match.Groups["percent"].Value, CultureInfo.InvariantCulture);
                var sizeVal = double.Parse(match.Groups["size"].Value, CultureInfo.InvariantCulture);
                var sizeUnit = match.Groups["unit"].Value;
                var speedVal = match.Groups["speed"].Success ? match.Groups["speed"].Value : "0";
                var speedUnit = match.Groups["speedUnit"].Success ? match.Groups["speedUnit"].Value : "B";
                var eta = match.Groups["eta"].Success ? match.Groups["eta"].Value : string.Empty;

                var totalBytes = ParseSizeToBytes(sizeVal, sizeUnit);
                var downloadedBytes = (long)(totalBytes * (Math.Clamp(percent, 0, 100) / 100.0));

                report = new DownloadProgressReport
                {
                    TotalBytes = totalBytes,
                    DownloadedBytes = downloadedBytes,
                    Speed = string.Equals(speedVal, "Unknown speed", StringComparison.OrdinalIgnoreCase)
                        ? "Unknown speed"
                        : $"{speedVal} {speedUnit}/s",
                    Eta = eta
                };
                return true;
            }

            match = PercentOnlyRegex.Match(line);
            if (match.Success && knownTotalBytes > 0)
            {
                var percent = double.Parse(match.Groups["percent"].Value, CultureInfo.InvariantCulture);
                var downloadedBytes = (long)(knownTotalBytes * (Math.Clamp(percent, 0, 100) / 100.0));

                report = new DownloadProgressReport
                {
                    TotalBytes = knownTotalBytes,
                    DownloadedBytes = downloadedBytes,
                    Speed = string.Empty,
                    Eta = string.Empty
                };
                return true;
            }

            return false;
        }

        private static int GetInt32OrDefault(JsonElement element)
        {
            return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var value)
                ? value
                : 0;
        }

        private static double GetDoubleOrDefault(JsonElement element)
        {
            return element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var value)
                ? value
                : 0.0;
        }

        private static string NormalizeToolError(string rawError)
        {
            if (string.IsNullOrWhiteSpace(rawError))
            {
                return "yt-dlp did not return a detailed error message.";
            }

            return rawError
                .Replace("\r", string.Empty)
                .Trim();
        }

        #endregion
    }
}
