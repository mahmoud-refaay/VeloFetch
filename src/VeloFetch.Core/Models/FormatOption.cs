namespace VeloFetch.Core.Models
{
    public class FormatOption
    {
        public string FormatId { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty;
        public string Resolution { get; set; } = string.Empty; // e.g., "1080p", "720p", "Audio only"
        public long? FileSize { get; set; }
        public double? Bitrate { get; set; } // in kbps
        public string VideoCodec { get; set; } = string.Empty;
        public string AudioCodec { get; set; } = string.Empty;
        public bool IsVideo { get; set; }
        public bool IsAudio { get; set; }

        public string DisplaySize => FileSize.HasValue
            ? $"{(double)FileSize.Value / (1024 * 1024):F1} MB"
            : "Unknown Size";

        public string DisplayInfo => IsAudio && !IsVideo
            ? $"{Extension} (Audio) - {DisplaySize}"
            : IsVideo && !IsAudio
                ? $"{Resolution} ({Extension}) - {VideoCodec} + audio - {DisplaySize}"
            : $"{Resolution} ({Extension}) - {VideoCodec} - {DisplaySize}";
    }
}
