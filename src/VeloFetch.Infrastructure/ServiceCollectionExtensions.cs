using System;
using Microsoft.Extensions.DependencyInjection;
using VeloFetch.Core.Interfaces;
using VeloFetch.Infrastructure.Database;
using VeloFetch.Infrastructure.Downloader;

namespace VeloFetch.Infrastructure
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddVeloFetchInfrastructure(this IServiceCollection services, DatabaseOptions databaseOptions)
        {
            if (databaseOptions == null)
                throw new ArgumentNullException(nameof(databaseOptions));

            services.AddSingleton(databaseOptions);
            services.AddSingleton<ISqliteConnectionFactory, SqliteConnectionFactory>();
            services.AddSingleton<IAppLogger, SqliteLogger>();
            services.AddSingleton<IDownloadJobRepository, SqliteDownloadJobRepository>();
            services.AddSingleton<ISettingsService, SqliteSettingsService>();
            services.AddSingleton<IDownloadEngine, YtDlpDownloadEngine>();

            return services;
        }
    }
}
