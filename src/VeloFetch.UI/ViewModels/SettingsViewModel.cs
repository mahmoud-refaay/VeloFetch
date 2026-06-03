using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using VeloFetch.Application.Services;
using VeloFetch.Core.Interfaces;
using VeloFetch.Core.Models;
using VeloFetch.UI.Helpers;
using WinForms = System.Windows.Forms;

namespace VeloFetch.UI.ViewModels
{
    public class SettingsViewModel : ViewModelBase
    {
        public sealed class LanguageOption
        {
            public LanguageOption(string code, string name)
            {
                Code = code;
                Name = name;
            }

            public string Code { get; }
            public string Name { get; }

            public override string ToString()
            {
                return Name;
            }
        }

        private readonly SettingsManager _settingsManager;
        private readonly IDownloadEngine _downloadEngine;

        private string _downloadDirectory = string.Empty;
        public string DownloadDirectory
        {
            get => _downloadDirectory;
            set => SetProperty(ref _downloadDirectory, value);
        }

        private int _maxConcurrentDownloads;
        public int MaxConcurrentDownloads
        {
            get => _maxConcurrentDownloads;
            set => SetProperty(ref _maxConcurrentDownloads, value);
        }

        private long _speedLimit;
        public long SpeedLimit
        {
            get => _speedLimit;
            set => SetProperty(ref _speedLimit, value);
        }

        private string _selectedTheme = "Dark";
        public string SelectedTheme
        {
            get => _selectedTheme;
            set => SetProperty(ref _selectedTheme, value);
        }

        private string _selectedLanguage = "en";
        public string SelectedLanguage
        {
            get => _selectedLanguage;
            set => SetProperty(ref _selectedLanguage, value);
        }

        public List<string> ThemesList { get; } = new() { "Light", "Dark" };

        public List<LanguageOption> LanguagesList { get; } = new()
        {
            new("en", "English"),
            new("ar", "العربية")
        };

        public ObservableCollection<DownloadToolHealth> ToolHealthItems { get; } = new();

        private string _toolHealthSummary = "Checking download tools...";
        public string ToolHealthSummary
        {
            get => _toolHealthSummary;
            set => SetProperty(ref _toolHealthSummary, value);
        }

        private bool _isToolHealthBusy;
        public bool IsToolHealthBusy
        {
            get => _isToolHealthBusy;
            set => SetProperty(ref _isToolHealthBusy, value);
        }

        public ICommand SaveCommand { get; }
        public ICommand BrowseDownloadDirectoryCommand { get; }
        public ICommand RefreshToolHealthCommand { get; }
        public ICommand PrepareToolsCommand { get; }

        public SettingsViewModel(SettingsManager settingsManager, IDownloadEngine downloadEngine)
        {
            _settingsManager = settingsManager;
            _downloadEngine = downloadEngine;
            SaveCommand = new AsyncRelayCommand(SaveSettingsAsync);
            BrowseDownloadDirectoryCommand = new RelayCommand(BrowseDownloadDirectory);
            RefreshToolHealthCommand = new AsyncRelayCommand(RefreshToolHealthAsync);
            PrepareToolsCommand = new AsyncRelayCommand(PrepareToolsAsync);

            _ = LoadSettingsAsync();
            _ = RefreshToolHealthAsync();
        }

        private async Task LoadSettingsAsync()
        {
            DownloadDirectory = await _settingsManager.GetDownloadDirectoryAsync();
            MaxConcurrentDownloads = await _settingsManager.GetMaxConcurrentDownloadsAsync();
            SpeedLimit = await _settingsManager.GetSpeedLimitAsync();
            SelectedTheme = await _settingsManager.GetThemeAsync();
            SelectedLanguage = await _settingsManager.GetLanguageAsync();
        }

        private async Task SaveSettingsAsync()
        {
            try
            {
                await _settingsManager.SetDownloadDirectoryAsync(DownloadDirectory);
                await _settingsManager.SetMaxConcurrentDownloadsAsync(MaxConcurrentDownloads);
                await _settingsManager.SetSpeedLimitAsync(SpeedLimit);
                await _settingsManager.SetThemeAsync(SelectedTheme);
                await _settingsManager.SetLanguageAsync(SelectedLanguage);

                // Dynamically apply theme and language instantly
                ThemeLanguageManager.SetTheme(SelectedTheme);
                ThemeLanguageManager.SetLanguage(SelectedLanguage);

                System.Windows.MessageBox.Show("Settings saved successfully!", "VeloFetch Settings", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error saving settings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BrowseDownloadDirectory()
        {
            using var dialog = new WinForms.FolderBrowserDialog
            {
                Description = "Choose the default VeloFetch download folder",
                SelectedPath = System.IO.Directory.Exists(DownloadDirectory) ? DownloadDirectory : string.Empty,
                UseDescriptionForTitle = true
            };

            if (dialog.ShowDialog() == WinForms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                DownloadDirectory = dialog.SelectedPath;
            }
        }

        private async Task RefreshToolHealthAsync()
        {
            await LoadToolHealthAsync(prepareTools: false);
        }

        private async Task PrepareToolsAsync()
        {
            await LoadToolHealthAsync(prepareTools: true);
        }

        private async Task LoadToolHealthAsync(bool prepareTools)
        {
            IsToolHealthBusy = true;
            ToolHealthSummary = prepareTools
                ? "Preparing download tools..."
                : "Checking download tools...";

            try
            {
                var health = prepareTools
                    ? await _downloadEngine.PrepareToolsAsync(CancellationToken.None)
                    : await _downloadEngine.GetHealthAsync(CancellationToken.None);

                ToolHealthItems.Clear();
                foreach (var tool in health.Tools)
                {
                    ToolHealthItems.Add(tool);
                }

                ToolHealthSummary = $"{health.Summary} Last checked {health.CheckedAt:t}.";
            }
            catch (Exception ex)
            {
                ToolHealthSummary = $"Tool check failed: {ex.Message}";
            }
            finally
            {
                IsToolHealthBusy = false;
            }
        }
    }
}
