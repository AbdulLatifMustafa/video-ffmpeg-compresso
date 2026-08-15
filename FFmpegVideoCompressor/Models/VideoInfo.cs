using System;
using System.IO;

namespace FFmpegVideoCompressor.Models
{
    public class VideoInfo
    {
        public string FilePath { get; set; } = string.Empty;
        public string FileName => Path.GetFileName(FilePath);
        public long FileSizeBytes { get; set; }
        public TimeSpan Duration { get; set; } = TimeSpan.Zero;
        public double DurationSeconds => Duration.TotalSeconds;

        public int Width { get; set; }
        public int Height { get; set; }
        public string Resolution => (Width > 0 && Height > 0) ? $"{Width}x{Height}" : "Unknown";

        public string VideoCodec { get; set; } = "Unknown";
        public string AudioCodec { get; set; } = "None";
        public double Fps { get; set; }
        public long Bitrate { get; set; }
        public string PixelFormat { get; set; } = "Unknown";
        public int AudioChannels { get; set; }
        public int AudioSampleRate { get; set; }

        public string FormattedDuration => Duration.TotalHours >= 1
            ? Duration.ToString(@"hh\:mm\:ss")
            : Duration.ToString(@"mm\:ss");

        public string FormattedFps => Fps > 0 ? $"{Fps:0.##} fps" : "Unknown";

        public string FormattedBitrate => Bitrate > 0 
            ? $"{(Bitrate / 1000.0):0} kbps" 
            : "Unknown";

        public string FormattedAudioSampleRate => AudioSampleRate > 0 
            ? $"{AudioSampleRate} Hz" 
            : "Unknown";
    }
}
