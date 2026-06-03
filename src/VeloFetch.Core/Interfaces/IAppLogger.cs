using System.Threading.Tasks;

namespace VeloFetch.Core.Interfaces
{
    public interface IAppLogger
    {
        Task LogInfoAsync(string source, string message);
        Task LogWarningAsync(string source, string message);
        Task LogErrorAsync(string source, string message, string? exception = null);
        Task LogCriticalAsync(string source, string message, string? exception = null);
    }
}
