using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VeloFetch.Core.Entities
{
    public class DownloadJob : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private Guid _id = Guid.NewGuid();
        public Guid Id
        {
            get => _id;
            set { if (_id != value) { _id = value; OnPropertyChanged(); } }
        }

        private string _title = string.Empty;
        public string Title
        {
            get => _title;
            set { if (_title != value) { _title = value; OnPropertyChanged(); } }
        }

        private string _url = string.Empty;
        public string Url
        {
            get => _url;
            set { if (_url != value) { _url = value; OnPropertyChanged(); } }
        }

        private string? _formatId;
        public string? FormatId
        {
            get => _formatId;
            set { if (_formatId != value) { _formatId = value; OnPropertyChanged(); } }
        }

        private string? _resolution;
        public string? Resolution
        {
            get => _resolution;
            set { if (_resolution != value) { _resolution = value; OnPropertyChanged(); } }
        }

        private string? _filePath;
        public string? FilePath
        {
            get => _filePath;
            set
            {
                if (_filePath != value)
                {
                    _filePath = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(CanOpenFile));
                    OnPropertyChanged(nameof(CanOpenFolder));
                }
            }
        }

        private DownloadStatus _status = DownloadStatus.Pending;
        public DownloadStatus Status
        {
            get => _status;
            set
            {
                if (_status != value)
                {
                    _status = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsFinished));
                    OnPropertyChanged(nameof(IsCompleted));
                    OnPropertyChanged(nameof(CanPause));
                    OnPropertyChanged(nameof(CanResume));
                    OnPropertyChanged(nameof(CanCancel));
                    OnPropertyChanged(nameof(CanOpenFile));
                    OnPropertyChanged(nameof(CanOpenFolder));
                    OnPropertyChanged(nameof(ProgressPercentage));
                }
            }
        }

        private long _totalSize;
        public long TotalSize
        {
            get => _totalSize;
            set
            {
                if (_totalSize != value)
                {
                    _totalSize = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(ProgressPercentage));
                }
            }
        }

        private long _downloadedSize;
        public long DownloadedSize
        {
            get => _downloadedSize;
            set
            {
                if (_downloadedSize != value)
                {
                    _downloadedSize = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(ProgressPercentage));
                }
            }
        }

        private string? _speed;
        public string? Speed
        {
            get => _speed;
            set { if (_speed != value) { _speed = value; OnPropertyChanged(); } }
        }

        private string? _errorMessage;
        public string? ErrorMessage
        {
            get => _errorMessage;
            set { if (_errorMessage != value) { _errorMessage = value; OnPropertyChanged(); } }
        }

        private DateTime _createdAt = DateTime.Now;
        public DateTime CreatedAt
        {
            get => _createdAt;
            set { if (_createdAt != value) { _createdAt = value; OnPropertyChanged(); } }
        }

        private DateTime? _finishedAt;
        public DateTime? FinishedAt
        {
            get => _finishedAt;
            set { if (_finishedAt != value) { _finishedAt = value; OnPropertyChanged(); } }
        }

        public bool IsFinished =>
            Status == DownloadStatus.Completed ||
            Status == DownloadStatus.Failed ||
            Status == DownloadStatus.Cancelled;

        public bool IsCompleted => Status == DownloadStatus.Completed;

        public bool CanPause => Status == DownloadStatus.Pending || Status == DownloadStatus.Downloading;

        public bool CanResume =>
            Status == DownloadStatus.Paused ||
            Status == DownloadStatus.Failed ||
            Status == DownloadStatus.Cancelled;

        public bool CanCancel => !IsFinished;

        public bool CanOpenFile => IsCompleted && !string.IsNullOrWhiteSpace(FilePath) && System.IO.File.Exists(FilePath);

        public bool CanOpenFolder
        {
            get
            {
                if (string.IsNullOrWhiteSpace(FilePath))
                {
                    return false;
                }

                if (System.IO.File.Exists(FilePath))
                {
                    return true;
                }

                var directory = System.IO.Path.GetDirectoryName(FilePath);
                return !string.IsNullOrWhiteSpace(directory) && System.IO.Directory.Exists(directory);
            }
        }

        public double ProgressPercentage
        {
            get
            {
                if (Status == DownloadStatus.Completed)
                {
                    return 100;
                }

                if (TotalSize <= 0)
                {
                    return 0;
                }

                var percentage = (double)DownloadedSize / TotalSize * 100;
                return Math.Clamp(percentage, 0, 100);
            }
        }
    }
}
