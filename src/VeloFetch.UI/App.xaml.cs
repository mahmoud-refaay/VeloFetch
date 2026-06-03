using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using VeloFetch.Application;
using VeloFetch.Infrastructure;
using VeloFetch.Infrastructure.Database;
using VeloFetch.UI.ViewModels;

namespace VeloFetch.UI
{
    public partial class App : System.Windows.Application
    {
        private readonly IServiceProvider _serviceProvider;

        public App()
        {
            RegisterExceptionHandlers();
            StartupDiagnostics.Write("App constructor started.");

            var services = new ServiceCollection();
            ConfigureServices(services);
            _serviceProvider = services.BuildServiceProvider();

            StartupDiagnostics.Write("Service provider built.");
        }

        private void ConfigureServices(IServiceCollection services)
        {
            var dbOptions = DatabaseOptions.CreateDefaultSqlite();

            // Register Infrastructure, Application, and UI services
            services.AddVeloFetchInfrastructure(dbOptions);
            services.AddVeloFetchApplication();

            // ViewModels
            services.AddSingleton<MainViewModel>();

            // View
            services.AddSingleton<MainWindow>();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            StartupDiagnostics.Write("OnStartup entered.");

            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();
            StartupDiagnostics.Write("Main window shown.");

            await InitializeApplicationAsync(mainWindow);
        }

        private async Task InitializeApplicationAsync(MainWindow mainWindow)
        {
            var dbOptions = _serviceProvider.GetRequiredService<DatabaseOptions>();
            var logger = _serviceProvider.GetRequiredService<Core.Interfaces.IAppLogger>();
            StartupDiagnostics.Write($"Startup initialization started. Database: {dbOptions.DatabasePath}");

            try
            {
                // Initialize the database before any data-backed view model starts loading data.
                await SqliteDatabaseInitializer.InitializeAsync(dbOptions);
                StartupDiagnostics.Write("SQLite database initialized.");

                // Log successful initialization
                await logger.LogInfoAsync("Startup", "Database successfully initialized and verified.");
                StartupDiagnostics.Write("Startup database log written.");

                // Resolve the data-backed shell only after storage is ready.
                var mainViewModel = _serviceProvider.GetRequiredService<MainViewModel>();
                StartupDiagnostics.Write("MainViewModel resolved.");
                mainWindow.DataContext = mainViewModel;
                StartupDiagnostics.Write("Main window DataContext assigned.");
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Write($"Startup initialization failed: {ex}");

                try
                {
                    // Attempt to log critical failure to database
                    await logger.LogCriticalAsync("Startup", "Critical failure initializing database on startup.", ex.ToString());
                }
                catch { }

                System.Windows.MessageBox.Show(
                    mainWindow,
                    $"Critical Error Initializing Database: {ex.Message}\nDatabase path: {dbOptions.DatabasePath}",
                    "VeloFetch Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                Shutdown();
            }
        }

        private static void RegisterExceptionHandlers()
        {
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
                StartupDiagnostics.Write($"Unhandled exception: {args.ExceptionObject}");

            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                StartupDiagnostics.Write($"Unobserved task exception: {args.Exception}");
                args.SetObserved();
            };

            Current.DispatcherUnhandledException += (_, args) =>
            {
                StartupDiagnostics.Write($"Dispatcher exception: {args.Exception}");
                args.Handled = false;
            };
        }

        private static class StartupDiagnostics
        {
            private static readonly object SyncRoot = new();

            public static void Write(string message)
            {
                try
                {
                    var directory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "VeloFetch");

                    Directory.CreateDirectory(directory);
                    var path = Path.Combine(directory, "startup.log");
                    var line = $"{DateTimeOffset.Now:O} | {message}{Environment.NewLine}";

                    lock (SyncRoot)
                    {
                        File.AppendAllText(path, line);
                    }
                }
                catch
                {
                    // Startup diagnostics must never block the application.
                }
            }
        }
    }
}
