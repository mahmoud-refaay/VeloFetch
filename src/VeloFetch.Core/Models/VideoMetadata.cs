using System.Collections.Generic;

namespace VeloFetch.Core.Models
{
    public class VideoMetadata
    {
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string ThumbnailUrl { get; set; } = string.Empty;
        public string Uploader { get; set; } = string.Empty;
        public double Duration { get; set; } // in seconds
        public List<FormatOption> Formats { get; set; } = new List<FormatOption>();

        public string DisplayDuration
        {
            get
            {
                var t = System.TimeSpan.FromSeconds(Duration);
                return t.Hours > 0
                    ? $"{t.Hours:D2}:{t.Minutes:D2}:{t.Seconds:D2}"
                    : $"{t.Minutes:D2}:{t.Seconds:D2}";
            }
        }
    }
}
