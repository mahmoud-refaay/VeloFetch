using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using VeloFetch.Application.Services;
using VeloFetch.Core.Interfaces;
using VeloFetch.UI.Helpers;

namespace VeloFetch.UI.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private ViewModelBase _currentViewModel;

        public ViewModelBase CurrentViewModel
        {
            get => _currentViewModel;
            set
            {
                if (SetProperty(ref _currentViewModel, value))
                {
                    OnPropertyChanged(nameof(IsAnalyzerSelected));
                    OnPropertyChanged(nameof(IsQueueSelected));
                    OnPropertyChanged(nameof(IsHistorySelected));
                    OnPropertyChanged(nameof(IsSettingsSelected));
                    OnPropertyChanged(nameof(IsDevelopersSelected));
                }
            }
        }

        public ICommand NavigateHomeCommand { get; }
        public ICommand NavigateQueueCommand { get; }
        public ICommand NavigateHistoryCommand { get; }
        public ICommand NavigateSettingsCommand { get; }
        public ICommand NavigateDevelopersCommand { get; }

        public bool IsAnalyzerSelected => ReferenceEquals(CurrentViewModel, AnalyzerVM);
        public bool IsQueueSelected => ReferenceEquals(CurrentViewModel, QueueVM);
        public bool IsHistorySelected => ReferenceEquals(CurrentViewModel, HistoryVM);
        public bool IsSettingsSelected => ReferenceEquals(CurrentViewModel, SettingsVM);
        public bool IsDevelopersSelected => ReferenceEquals(CurrentViewModel, DevelopersVM);

        public AnalyzerViewModel AnalyzerVM { get; }
        public QueueViewModel QueueVM { get; }
        public HistoryViewModel HistoryVM { get; }
        public SettingsViewModel SettingsVM { get; }
        public DevelopersViewModel DevelopersVM { get; }

        public MainViewModel(
            IDownloadEngine downloadEngine,
            IDownloadJobRepository downloadJobRepository,
            SettingsManager settingsManager,
            QueueManager queueManager)
        {
            // Initialize Sub-ViewModels
            AnalyzerVM = new AnalyzerViewModel(downloadEngine, queueManager, settingsManager);
            QueueVM = new QueueViewModel(queueManager, downloadJobRepository);
            HistoryVM = new HistoryViewModel(downloadJobRepository);
            SettingsVM = new SettingsViewModel(settingsManager, downloadEngine);
            DevelopersVM = new DevelopersViewModel();
            AnalyzerVM.RequestNavigateToDownloads += () => NavigateTo(QueueVM);

            // Set Initial View
            _currentViewModel = AnalyzerVM;

            // Navigation Commands
            NavigateHomeCommand = new RelayCommand(() => NavigateTo(AnalyzerVM));
            NavigateQueueCommand = new RelayCommand(() => NavigateTo(QueueVM));
            NavigateHistoryCommand = new RelayCommand(() => NavigateTo(HistoryVM));
            NavigateSettingsCommand = new RelayCommand(() => NavigateTo(SettingsVM));
            NavigateDevelopersCommand = new RelayCommand(() => NavigateTo(DevelopersVM));

            // Load initial theme and language from settings
            LoadAppSettings(settingsManager);
        }

        private async void LoadAppSettings(SettingsManager settingsManager)
        {
            var theme = await settingsManager.GetThemeAsync();
            var lang = await settingsManager.GetLanguageAsync();

            ThemeLanguageManager.SetTheme(theme);
            ThemeLanguageManager.SetLanguage(lang);
        }

        private void NavigateTo(ViewModelBase targetViewModel)
        {
            CurrentViewModel = targetViewModel;
            if (ReferenceEquals(targetViewModel, QueueVM))
            {
                _ = QueueVM.LoadActiveJobsAsync();
            }
            else if (ReferenceEquals(targetViewModel, HistoryVM))
            {
                _ = HistoryVM.LoadHistoryAsync();
            }
        }
    }
}
