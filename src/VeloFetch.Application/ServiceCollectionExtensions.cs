using Microsoft.Extensions.DependencyInjection;
using VeloFetch.Application.Services;

namespace VeloFetch.Application
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddVeloFetchApplication(this IServiceCollection services)
        {
            services.AddSingleton<SettingsManager>();
            services.AddSingleton<QueueManager>();

            return services;
        }
    }
}
