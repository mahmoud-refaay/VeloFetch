using System;
using System.IO;
using System.Threading.Tasks;
using VeloFetch.Core.Configuration;
using VeloFetch.Core.Interfaces;

namespace VeloFetch.Application.Services
{
    public class SettingsManager
    {
        private readonly ISettingsService _settingsService;

        public SettingsManager(ISettingsService settingsService)
        {
            _settingsService = settingsService;
        }

        public async Task<string> GetDownloadDirectoryAsync()
        {
            var rawPath = await _settingsService.GetSettingAsync(AppSettingDefinitions.DownloadDirectory);
            return Environment.ExpandEnvironmentVariables(rawPath);
        }

        public async Task SetDownloadDirectoryAsync(string path)
        {
            await _settingsService.SetSettingAsync(AppSettingDefinitions.DownloadDirectory, path);
        }

        public async Task<int> GetMaxConcurrentDownloadsAsync()
        {
            return await _settingsService.GetSettingAsync(AppSettingDefinitions.MaxConcurrentDownloads);
        }

        public async Task SetMaxConcurrentDownloadsAsync(int count)
        {
            await _settingsService.SetSettingAsync(AppSettingDefinitions.MaxConcurrentDownloads, count);
        }

        public async Task<long> GetSpeedLimitAsync()
        {
            return await _settingsService.GetSettingAsync(AppSettingDefinitions.SpeedLimit);
        }

        public async Task SetSpeedLimitAsync(long limit)
        {
            await _settingsService.SetSettingAsync(AppSettingDefinitions.SpeedLimit, limit);
        }

        public async Task<string> GetThemeAsync()
        {
            return await _settingsService.GetSettingAsync(AppSettingDefinitions.Theme);
        }

        public async Task SetThemeAsync(string theme)
        {
            await _settingsService.SetSettingAsync(AppSettingDefinitions.Theme, theme);
        }

        public async Task<string> GetLanguageAsync()
        {
            return await _settingsService.GetSettingAsync(AppSettingDefinitions.Language);
        }

        public async Task SetLanguageAsync(string lang)
        {
            await _settingsService.SetSettingAsync(AppSettingDefinitions.Language, lang);
        }

        public async Task<bool> GetAutoUpdateYtDlpAsync()
        {
            return await _settingsService.GetSettingAsync(AppSettingDefinitions.AutoUpdateYtDlp);
        }

        public async Task SetAutoUpdateYtDlpAsync(bool enable)
        {
            await _settingsService.SetSettingAsync(AppSettingDefinitions.AutoUpdateYtDlp, enable);
        }
    }
}
