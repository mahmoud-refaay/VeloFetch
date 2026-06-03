using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using VeloFetch.Core.Entities;

namespace VeloFetch.UI.Helpers;

public sealed class DownloadStatusTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value is DownloadStatus status
            ? status switch
            {
                DownloadStatus.Pending => "StatusPending",
                DownloadStatus.Downloading => "StatusDownloading",
                DownloadStatus.Paused => "StatusPaused",
                DownloadStatus.Completed => "StatusCompleted",
                DownloadStatus.Failed => "StatusFailed",
                DownloadStatus.Cancelled => "StatusCancelled",
                _ => "StatusPending"
            }
            : "StatusPending";

        return System.Windows.Application.Current?.TryFindResource(key) as string ?? value?.ToString() ?? string.Empty;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

public sealed class DownloadStatusBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value is DownloadStatus status
            ? status switch
            {
                DownloadStatus.Pending => "StatusPendingBrush",
                DownloadStatus.Downloading => "StatusActiveBrush",
                DownloadStatus.Paused => "StatusWarningBrush",
                DownloadStatus.Completed => "StatusSuccessBrush",
                DownloadStatus.Failed => "StatusDangerBrush",
                DownloadStatus.Cancelled => "StatusMutedBrush",
                _ => "StatusPendingBrush"
            }
            : "StatusPendingBrush";

        return System.Windows.Application.Current?.TryFindResource(key) as System.Windows.Media.Brush
            ?? System.Windows.Media.Brushes.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
