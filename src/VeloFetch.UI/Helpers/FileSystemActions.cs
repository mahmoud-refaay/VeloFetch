using System;
using System.Diagnostics;
using System.IO;

namespace VeloFetch.UI.Helpers;

public static class FileSystemActions
{
    public static bool CanOpenFile(string? filePath)
    {
        return !string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath);
    }

    public static bool CanOpenContainingFolder(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return false;
        }

        var directory = File.Exists(filePath)
            ? Path.GetDirectoryName(filePath)
            : filePath;

        return !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory);
    }

    public static void OpenFile(string? filePath)
    {
        if (!CanOpenFile(filePath))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = filePath!,
            UseShellExecute = true
        });
    }

    public static void OpenContainingFolder(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        if (File.Exists(filePath))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{filePath}\"",
                UseShellExecute = true
            });
            return;
        }

        if (Directory.Exists(filePath))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true
            });
        }
    }
}
