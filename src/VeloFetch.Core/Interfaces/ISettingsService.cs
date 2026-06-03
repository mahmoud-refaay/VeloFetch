using System.Threading.Tasks;
using VeloFetch.Core.Configuration;

namespace VeloFetch.Core.Interfaces
{
    public interface ISettingsService
    {
        Task<string> GetSettingAsync(string key, string defaultValue);
        Task SetSettingAsync(string key, string value);
        Task<T> GetSettingAsync<T>(string key, T defaultValue);
        Task SetSettingAsync<T>(string key, T value);
        Task<T> GetSettingAsync<T>(AppSettingDefinition<T> definition);
        Task SetSettingAsync<T>(AppSettingDefinition<T> definition, T value);
    }
}
