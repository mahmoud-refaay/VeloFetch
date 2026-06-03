using System;
using System.Data;
using System.Threading.Tasks;
using Dapper;
using VeloFetch.Core.Configuration;
using VeloFetch.Core.Interfaces;

namespace VeloFetch.Infrastructure.Database
{
    public class SqlServerSettingsService : ISettingsService
    {
        private readonly IDbConnectionFactory _connectionFactory;

        public SqlServerSettingsService(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        }

        public async Task<string> GetSettingAsync(string key, string defaultValue)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync();

            var parameters = new DynamicParameters();
            parameters.Add("@SettingKey", key);

            var command = new CommandDefinition(
                StoredProcedures.GetApplicationSetting,
                parameters,
                commandType: CommandType.StoredProcedure
            );

            var val = await connection.QueryFirstOrDefaultAsync<string>(command);
            return val ?? defaultValue;
        }

        public async Task SetSettingAsync(string key, string value)
        {
            using var connection = await _connectionFactory.CreateOpenConnectionAsync();

            var parameters = new DynamicParameters();
            parameters.Add("@SettingKey", key);
            parameters.Add("@SettingValue", value);

            var command = new CommandDefinition(
                StoredProcedures.SetApplicationSetting,
                parameters,
                commandType: CommandType.StoredProcedure
            );

            await connection.ExecuteAsync(command);
        }

        public async Task<T> GetSettingAsync<T>(string key, T defaultValue)
        {
            var valStr = await GetSettingAsync(key, string.Empty);
            if (string.IsNullOrEmpty(valStr))
                return defaultValue;

            try
            {
                if (typeof(T) == typeof(bool))
                {
                    return (T)(object)bool.Parse(valStr);
                }
                return (T)Convert.ChangeType(valStr, typeof(T));
            }
            catch
            {
                return defaultValue;
            }
        }

        public async Task SetSettingAsync<T>(string key, T value)
        {
            var valStr = value?.ToString() ?? string.Empty;
            await SetSettingAsync(key, valStr);
        }

        public async Task<T> GetSettingAsync<T>(AppSettingDefinition<T> definition)
        {
            return await GetSettingAsync(definition.Key, definition.DefaultValue);
        }

        public async Task SetSettingAsync<T>(AppSettingDefinition<T> definition, T value)
        {
            await SetSettingAsync(definition.Key, value);
        }
    }
}
