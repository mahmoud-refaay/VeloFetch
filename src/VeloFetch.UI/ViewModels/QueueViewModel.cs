using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using VeloFetch.Application.Services;
using VeloFetch.Core.Entities;
using VeloFetch.Core.Interfaces;
using VeloFetch.UI.Helpers;

namespace VeloFetch.UI.ViewModels
{
    public class QueueViewModel : ViewModelBase
    {
        private readonly QueueManager _queueManager;
        private readonly IDownloadJobRepository _downloadJobRepository;

        public ObservableCollection<DownloadJob> ActiveJobs { get; } = new();

        public ICommand PauseCommand { get; }
        public ICommand ResumeCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand PlayCommand { get; }
        public ICommand OpenFolderCommand { get; }

        public bool IsQueueEmpty => ActiveJobs.Count == 0;
        public bool HasActiveJobs => ActiveJobs.Count > 0;

        public QueueViewModel(QueueManager queueManager, IDownloadJobRepository downloadJobRepository)
        {
            _queueManager = queueManager;
            _downloadJobRepository = downloadJobRepository;

            PauseCommand = new AsyncRelayCommand<DownloadJob>(PauseJobAsync);
            ResumeCommand = new AsyncRelayCommand<DownloadJob>(ResumeJobAsync);
            CancelCommand = new AsyncRelayCommand<DownloadJob>(CancelJobAsync);
            PlayCommand = new RelayCommand<DownloadJob>(PlayJobFile);
            OpenFolderCommand = new RelayCommand<DownloadJob>(OpenJobFolder);

            // Hook up queue events
            _queueManager.JobProgressUpdated += OnJobProgressUpdated;
            _queueManager.JobStatusChanged += OnJobStatusChanged;

            ActiveJobs.CollectionChanged += (s, e) =>
            {
                OnPropertyChanged(nameof(IsQueueEmpty));
                OnPropertyChanged(nameof(HasActiveJobs));
            };

            // Load initial active jobs list
            _ = LoadActiveJobsAsync();
        }

        public async Task LoadActiveJobsAsync()
        {
            var jobs = await _downloadJobRepository.GetAllAsync();
            var queueJobs = jobs
                .Where(j =>
                    j.Status == DownloadStatus.Pending ||
                    j.Status == DownloadStatus.Downloading ||
                    j.Status == DownloadStatus.Paused ||
                    j.Status == DownloadStatus.Completed ||
                    j.Status == DownloadStatus.Failed ||
                    j.Status == DownloadStatus.Cancelled)
                .OrderBy(j => j.IsFinished ? 1 : 0)
                .ThenByDescending(j => j.CreatedAt)
                .Take(50)
                .ToList();

            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher != null)
            {
                dispatcher.Invoke(() =>
                {
                    ActiveJobs.Clear();
                    foreach (var job in queueJobs)
                    {
                        ActiveJobs.Add(job);
                    }
                });
            }
        }

        private void OnJobProgressUpdated(DownloadJob job)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null) return;

            dispatcher.Invoke(() =>
            {
                var existing = ActiveJobs.FirstOrDefault(j => j.Id == job.Id);
                if (existing != null)
                {
                    existing.TotalSize = job.TotalSize;
                    existing.DownloadedSize = job.DownloadedSize;
                    if (job.Speed == "MERGING")
                    {
                        existing.Speed = System.Windows.Application.Current?.TryFindResource("Merging") as string ?? "Merging...";
                    }
                    else
                    {
                        existing.Speed = job.Speed;
                    }
                    existing.Status = job.Status;
                    existing.ErrorMessage = job.ErrorMessage;
                    existing.FinishedAt = job.FinishedAt;
                    existing.FilePath = job.FilePath;
                }
                else
                {
                    ActiveJobs.Add(job);
                }
            });
        }

        private void OnJobStatusChanged(DownloadJob job)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null) return;

            dispatcher.Invoke(() =>
            {
                var existing = ActiveJobs.FirstOrDefault(j => j.Id == job.Id);

                if (existing != null)
                {
                    existing.Status = job.Status;
                    existing.DownloadedSize = job.DownloadedSize;
                    existing.TotalSize = job.TotalSize;
                    if (job.Speed == "MERGING")
                    {
                        existing.Speed = System.Windows.Application.Current?.TryFindResource("Merging") as string ?? "Merging...";
                    }
                    else
                    {
                        existing.Speed = job.Speed;
                    }
                    existing.ErrorMessage = job.ErrorMessage;
                    existing.FinishedAt = job.FinishedAt;
                    existing.FilePath = job.FilePath;
                }
                else
                {
                    ActiveJobs.Insert(0, job);
                }
            });
        }

        private async Task PauseJobAsync(DownloadJob? job)
        {
            if (job == null) return;
            await _queueManager.PauseJobAsync(job.Id);
        }

        private async Task ResumeJobAsync(DownloadJob? job)
        {
            if (job == null) return;
            await _queueManager.ResumeJobAsync(job.Id);
        }

        private async Task CancelJobAsync(DownloadJob? job)
        {
            if (job == null) return;
            await _queueManager.CancelJobAsync(job.Id);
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
