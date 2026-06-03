using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using VeloFetch.Application.Services;
using VeloFetch.Core.Interfaces;
using VeloFetch.Core.Models;
using WinForms = System.Windows.Forms;

namespace VeloFetch.UI.ViewModels
{
    public class AnalyzerViewModel : ViewModelBase
    {
        private readonly IDownloadEngine _downloadEngine;
        private readonly QueueManager _queueManager;
        private readonly SettingsManager _settingsManager;

        public List<string> DownloadModes { get; } = new() { "Video", "Audio" };
        public ObservableCollection<FormatOption> AvailableFormats { get; } = new();

        private string _url = string.Empty;
        public string Url
        {
            get => _url;
            set
            {
                SetProperty(ref _url, value);
                ((AsyncRelayCommand)AnalyzeCommand).NotifyCanExecuteChanged();
            }
        }

        private bool _isAnalyzing;
        public bool IsAnalyzing
        {
            get => _isAnalyzing;
            private set
            {
                if (SetProperty(ref _isAnalyzing, value))
                {
                    OnPropertyChanged(nameof(ShowAnalyzeHint));
                    ((AsyncRelayCommand)AnalyzeCommand).NotifyCanExecuteChanged();
                }
            }
        }

        private string? _errorMessage;
        public string? ErrorMessage
        {
            get => _errorMessage;
            private set
            {
                if (SetProperty(ref _errorMessage, value))
                {
                    OnPropertyChanged(nameof(HasError));
                    OnPropertyChanged(nameof(ShowAnalyzeHint));
                }
            }
        }

        public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
        public bool ShowAnalyzeHint => !IsAnalyzing && !HasError && !HasMetadata;

        private VideoMetadata? _metadata;
        public VideoMetadata? Metadata
        {
            get => _metadata;
            private set
            {
                if (SetProperty(ref _metadata, value))
                {
                    OnPropertyChanged(nameof(HasMetadata));
                    OnPropertyChanged(nameof(ShowAnalyzeHint));
                    ((RelayCommand)OpenSourcePageCommand).NotifyCanExecuteChanged();
                }
            }
        }

        public bool HasMetadata => Metadata != null;

        private string _selectedDownloadMode = "Video";
        public string SelectedDownloadMode
        {
            get => _selectedDownloadMode;
            set
            {
                if (SetProperty(ref _selectedDownloadMode, value))
                {
                    RefreshAvailableFormats();
                }
            }
        }

        private FormatOption? _selectedFormat;
        public FormatOption? SelectedFormat
        {
            get => _selectedFormat;
            set
            {
                SetProperty(ref _selectedFormat, value);
                ((AsyncRelayCommand)DownloadCommand).NotifyCanExecuteChanged();
            }
        }

        private string _outputFileName = string.Empty;
        public string OutputFileName
        {
            get => _outputFileName;
            set
            {
                if (SetProperty(ref _outputFileName, value))
                {
                    ((AsyncRelayCommand)DownloadCommand).NotifyCanExecuteChanged();
                }
            }
        }

        private string _downloadDirectory = string.Empty;
        public string DownloadDirectory
        {
            get => _downloadDirectory;
            set
            {
                if (SetProperty(ref _downloadDirectory, value))
                {
                    ((AsyncRelayCommand)DownloadCommand).NotifyCanExecuteChanged();
                }
            }
        }

        public bool HasFormats => AvailableFormats.Count > 0;

        public ICommand AnalyzeCommand { get; }
        public ICommand DownloadCommand { get; }
        public ICommand OpenSourcePageCommand { get; }
        public ICommand BrowseDownloadDirectoryCommand { get; }

        public event Action? RequestNavigateToDownloads;

        public AnalyzerViewModel(
            IDownloadEngine downloadEngine,
            QueueManager queueManager,
            SettingsManager settingsManager)
        {
            _downloadEngine = downloadEngine;
            _queueManager = queueManager;
            _settingsManager = settingsManager;

            AnalyzeCommand = new AsyncRelayCommand(AnalyzeUrlAsync, CanAnalyze);
            DownloadCommand = new AsyncRelayCommand(StartDownloadAsync, CanDownload);
            OpenSourcePageCommand = new RelayCommand(OpenSourcePage, CanOpenSourcePage);
            BrowseDownloadDirectoryCommand = new RelayCommand(BrowseDownloadDirectory);

            AvailableFormats.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasFormats));
            _ = LoadDefaultsAsync();
        }

        private bool CanAnalyze()
        {
            return !string.IsNullOrWhiteSpace(Url?.Trim()) && !IsAnalyzing;
        }

        private async Task AnalyzeUrlAsync()
        {
            IsAnalyzing = true;
            ErrorMessage = null;
            Metadata = null;
            SelectedFormat = null;

            try
            {
                var normalizedUrl = Url.Trim();
                Url = normalizedUrl;

                if (await IsUrlBlockedByFamilyDnsAsync(normalizedUrl))
                {
                    ErrorMessage = System.Windows.Application.Current?.TryFindResource("ErrorBlockedUrl") as string 
                        ?? "Access to this site is blocked due to safety content filtering.";
                    return;
                }

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));
                Metadata = await _downloadEngine.AnalyzeUrlAsync(normalizedUrl, cts.Token);
                RefreshAvailableFormats();
                OutputFileName = BuildDefaultFileName();
                OnPropertyChanged(nameof(HasMetadata));
                ((RelayCommand)OpenSourcePageCommand).NotifyCanExecuteChanged();
            }
            catch (Exception ex)
            {
                ErrorMessage = ex.Message;
            }
            finally
            {
                IsAnalyzing = false;
            }
        }

        private bool CanDownload()
        {
            return Metadata != null
                && SelectedFormat != null
                && !string.IsNullOrWhiteSpace(OutputFileName)
                && !string.IsNullOrWhiteSpace(DownloadDirectory);
        }

        private async Task StartDownloadAsync()
        {
            if (Metadata == null || SelectedFormat == null) return;

            try
            {
                var normalizedUrl = Url.Trim();
                Url = normalizedUrl;

                if (await IsUrlBlockedByFamilyDnsAsync(normalizedUrl))
                {
                    ErrorMessage = System.Windows.Application.Current?.TryFindResource("ErrorBlockedUrl") as string 
                        ?? "Access to this site is blocked due to safety content filtering.";
                    return;
                }

                await _queueManager.AddJobAsync(
                    normalizedUrl,
                    SelectedFormat,
                    Metadata.Title,
                    OutputFileName,
                    DownloadDirectory);

                ErrorMessage = null;
                RequestNavigateToDownloads?.Invoke();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Queue error: {ex.Message}";
            }
        }

        private async Task LoadDefaultsAsync()
        {
            DownloadDirectory = await _settingsManager.GetDownloadDirectoryAsync();
        }

        private void RefreshAvailableFormats()
        {
            AvailableFormats.Clear();

            if (Metadata?.Formats == null)
            {
                SelectedFormat = null;
                return;
            }

            IEnumerable<FormatOption> formats;
            if (SelectedDownloadMode == "Audio")
            {
                formats = Metadata.Formats
                    .Where(f => f.IsAudio && (!f.IsVideo || string.Equals(f.Resolution, "Audio only", StringComparison.OrdinalIgnoreCase)))
                    .OrderByDescending(f => f.Bitrate ?? 0)
                    .ThenBy(f => f.Extension);
            }
            else
            {
                formats = Metadata.Formats
                    .Where(f => f.IsVideo)
                    .OrderBy(f => IsMp4Friendly(f) ? 0 : 1)
                    .ThenByDescending(f => ExtractResolution(f.Resolution))
                    .ThenBy(f => f.IsAudio ? 0 : 1)
                    .ThenByDescending(f => f.Bitrate ?? 0)
                    .ThenBy(f => f.Extension);
            }

            foreach (var format in formats)
            {
                AvailableFormats.Add(format);
            }

            SelectedFormat = AvailableFormats.FirstOrDefault();
            if (Metadata != null)
            {
                OutputFileName = BuildDefaultFileName();
            }
        }

        private string BuildDefaultFileName()
        {
            var baseName = Metadata == null
                ? "download"
                : SanitizeFileName(Metadata.Title);

            if (string.IsNullOrWhiteSpace(baseName))
            {
                baseName = "download";
            }

            var suffix = SelectedDownloadMode == "Audio" ? "_audio" : string.Empty;
            return $"{baseName}{suffix}";
        }

        private static int ExtractResolution(string? resolution)
        {
            if (string.IsNullOrWhiteSpace(resolution))
            {
                return 0;
            }

            var digits = new string(resolution.TakeWhile(c => char.IsDigit(c)).ToArray());
            return int.TryParse(digits, out var value) ? value : 0;
        }

        private static bool IsMp4Friendly(FormatOption format)
        {
            return string.Equals(format.Extension, "mp4", StringComparison.OrdinalIgnoreCase)
                || string.Equals(format.Extension, "m4v", StringComparison.OrdinalIgnoreCase);
        }

        private static string SanitizeFileName(string rawValue)
        {
            return string.Join("_", rawValue.Split(Path.GetInvalidFileNameChars())).Trim();
        }

        private bool CanOpenSourcePage()
        {
            return !string.IsNullOrWhiteSpace(Metadata?.Url ?? Url);
        }

        private void OpenSourcePage()
        {
            var targetUrl = Metadata?.Url ?? Url;
            if (string.IsNullOrWhiteSpace(targetUrl))
            {
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = targetUrl,
                UseShellExecute = true
            });
        }

        private void BrowseDownloadDirectory()
        {
            using var dialog = new WinForms.FolderBrowserDialog
            {
                Description = "Choose where VeloFetch should save this download",
                SelectedPath = Directory.Exists(DownloadDirectory) ? DownloadDirectory : string.Empty,
                UseDescriptionForTitle = true
            };

            if (dialog.ShowDialog() == WinForms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                DownloadDirectory = dialog.SelectedPath;
            }
        }

        private async Task<bool> IsUrlBlockedByFamilyDnsAsync(string url)
        {
            try
            {
                var host = ExtractHost(url);
                if (string.IsNullOrWhiteSpace(host)) return false;

                using var client = new System.Net.Http.HttpClient();
                client.Timeout = TimeSpan.FromSeconds(5);
                client.DefaultRequestHeaders.Add("Accept", "application/dns-json");

                var queryUrl = $"https://family.cloudflare-dns.com/dns-query?name={Uri.EscapeDataString(host)}&type=A";
                var responseString = await client.GetStringAsync(queryUrl);

                using var doc = System.Text.Json.JsonDocument.Parse(responseString);
                var root = doc.RootElement;

                if (root.TryGetProperty("Answer", out var answerProp) && answerProp.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    foreach (var item in answerProp.EnumerateArray())
                    {
                        if (item.TryGetProperty("data", out var dataProp))
                        {
                            var data = dataProp.GetString();
                            if (data == "0.0.0.0" || data == "::")
                            {
                                return true;
                            }
                        }
                    }
                }
            }
            catch
            {
                // Fallback in case of timeout or offline mode
            }

            return false;
        }

        private static string ExtractHost(string url)
        {
            try
            {
                if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && 
                    !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    url = "https://" + url;
                }
                var uri = new Uri(url);
                return uri.Host;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
