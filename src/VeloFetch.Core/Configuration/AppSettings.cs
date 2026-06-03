using System;

namespace VeloFetch.Core.Configuration
{
    public sealed class AppSettingDefinition<T>
    {
        public AppSettingDefinition(string key, T defaultValue)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Setting key cannot be null or whitespace.", nameof(key));
            }

            Key = key;
            DefaultValue = defaultValue;
        }

        public string Key { get; }
        public T DefaultValue { get; }
    }

    public static class AppSettingDefinitions
    {
        public static readonly AppSettingDefinition<string> DownloadDirectory = new("DownloadDirectory", "%USERPROFILE%\\Downloads\\VeloFetch");
        public static readonly AppSettingDefinition<int> MaxConcurrentDownloads = new("MaxConcurrentDownloads", 2);
        public static readonly AppSettingDefinition<long> SpeedLimit = new("SpeedLimit", 0L);
        public static readonly AppSettingDefinition<string> Theme = new("Theme", "Dark");
        public static readonly AppSettingDefinition<string> Language = new("Language", "en");
        public static readonly AppSettingDefinition<bool> AutoUpdateYtDlp = new("AutoUpdateYtDlp", true);
    }

    public sealed class AppSettings
    {
        public string DownloadDirectory { get; init; } = AppSettingDefinitions.DownloadDirectory.DefaultValue;
        public int MaxConcurrentDownloads { get; init; } = AppSettingDefinitions.MaxConcurrentDownloads.DefaultValue;
        public long SpeedLimit { get; init; } = AppSettingDefinitions.SpeedLimit.DefaultValue;
        public string Theme { get; init; } = AppSettingDefinitions.Theme.DefaultValue;
        public string Language { get; init; } = AppSettingDefinitions.Language.DefaultValue;
        public bool AutoUpdateYtDlp { get; init; } = AppSettingDefinitions.AutoUpdateYtDlp.DefaultValue;
    }
}
