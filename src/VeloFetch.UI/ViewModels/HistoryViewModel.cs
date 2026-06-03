using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using VeloFetch.Core.Entities;
using VeloFetch.Core.Interfaces;
using VeloFetch.UI.Helpers;

namespace VeloFetch.UI.ViewModels
{
    public class HistoryViewModel : ViewModelBase
    {
        private readonly IDownloadJobRepository _downloadJobRepository;

        public ObservableCollection<DownloadJob> CompletedJobs { get; } = new();

        public ICommand LoadHistoryCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand PlayCommand { get; }
        public ICommand OpenFolderCommand { get; }

        public bool IsHistoryEmpty => CompletedJobs.Count == 0;
        public bool HasHistoryJobs => CompletedJobs.Count > 0;

        public HistoryViewModel(IDownloadJobRepository downloadJobRepository)
        {
            _downloadJobRepository = downloadJobRepository;

            LoadHistoryCommand = new AsyncRelayCommand(LoadHistoryAsync);
            DeleteCommand = new AsyncRelayCommand<DownloadJob>(DeleteHistoryItemAsync);
            PlayCommand = new RelayCommand<DownloadJob>(PlayJobFile);
            OpenFolderCommand = new RelayCommand<DownloadJob>(OpenJobFolder);

            CompletedJobs.CollectionChanged += (s, e) =>
            {
                OnPropertyChanged(nameof(IsHistoryEmpty));
                OnPropertyChanged(nameof(HasHistoryJobs));
            };

            _ = LoadHistoryAsync();
        }

        public async Task LoadHistoryAsync()
        {
            var jobs = await _downloadJobRepository.GetAllAsync();
            var finishedJobs = jobs.Where(j => j.Status == DownloadStatus.Completed || j.Status == DownloadStatus.Failed || j.Status == DownloadStatus.Cancelled);

            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher != null)
            {
                dispatcher.Invoke(() =>
                {
                    CompletedJobs.Clear();
                    foreach (var job in finishedJobs)
                    {
                        CompletedJobs.Add(job);
                    }
                });
            }
        }

        private async Task DeleteHistoryItemAsync(DownloadJob? job)
        {
            if (job == null) return;

            try
            {
                await _downloadJobRepository.DeleteAsync(job.Id);

                var dispatcher = System.Windows.Application.Current?.Dispatcher;
                dispatcher?.Invoke(() => CompletedJobs.Remove(job));
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error deleting history: {ex.Message}");
            }
        }

        private static void PlayJobFile(DownloadJob? job)
        {
            FileSystemActions.OpenFile(job?.FilePath);
        }

        private static void OpenJobFolder(DownloadJob? job)
        {
            FileSystemActions.OpenContainingFolder(job?.FilePath);
        }
    }
}
