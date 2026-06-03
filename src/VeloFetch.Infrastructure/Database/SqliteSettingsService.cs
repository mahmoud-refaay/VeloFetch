using System;
using System.Threading.Tasks;
using Dapper;
using VeloFetch.Core.Configuration;
using VeloFetch.Core.Interfaces;

namespace VeloFetch.Infrastructure.Database
{
    public sealed class SqliteSettingsService : ISettingsService
    {
        private readonly ISqliteConnectionFactory _connectionFactory;

        public SqliteSettingsService(ISqliteConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        }

        public async Task<string> GetSettingAsync(string key, string defaultValue)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            const string sql = "SELECT SettingValue FROM ApplicationSettings WHERE SettingKey = @Key LIMIT 1;";
            var value = await connection.QueryFirstOrDefaultAsync<string>(sql, new { Key = key });
            return value ?? defaultValue;
        }

        public async Task SetSettingAsync(string key, string value)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            const string sql = @"
                INSERT INTO ApplicationSettings (SettingKey, SettingValue, Description, UpdatedAt)
                VALUES (@Key, @Value, '', datetime('now'))
                ON CONFLICT(SettingKey) DO UPDATE SET
                    SettingValue = excluded.SettingValue,
                    UpdatedAt = datetime('now');";

            await connection.ExecuteAsync(sql, new { Key = key, Value = value });
        }

        public async Task<T> GetSettingAsync<T>(string key, T defaultValue)
        {
            var value = await GetSettingAsync(key, string.Empty);
            if (string.IsNullOrEmpty(value))
            {
                return defaultValue;
            }

            try
            {
                if (typeof(T) == typeof(bool))
                {
                    return (T)(object)bool.Parse(value);
                }

                return (T)Convert.ChangeType(value, typeof(T));
            }
            catch
            {
                return defaultValue;
            }
        }

        public Task SetSettingAsync<T>(string key, T value)
        {
            return SetSettingAsync(key, value?.ToString() ?? string.Empty);
        }

        public Task<T> GetSettingAsync<T>(AppSettingDefinition<T> definition)
        {
            return GetSettingAsync(definition.Key, definition.DefaultValue);
        }

        public Task SetSettingAsync<T>(AppSettingDefinition<T> definition, T value)
        {
            return SetSettingAsync(definition.Key, value);
        }
    }
}
