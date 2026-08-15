using System;
using System.IO;

namespace FFmpegVideoCompressor.Models
{
    public enum QueueStatus
    {
        Waiting,
        Processing,
        Completed,
        Failed,
        Cancelled,
        Paused
    }

    public class QueueItem
    {
        public long Id { get; set; }
        public string InputFilePath { get; set; } = string.Empty;
        public string OutputFilePath { get; set; } = string.Empty;
        public string FileName => Path.GetFileName(InputFilePath);
        
        public VideoInfo? VideoInfo { get; set; }
        public CompressionSettings Settings { get; set; } = new();

        public QueueStatus Status { get; set; } = QueueStatus.Waiting;
        public double ProgressPercentage { get; set; } = 0;

        public long InputSizeBytes { get; set; }
        public long OutputSizeBytes { get; set; }
        public double DurationSeconds { get; set; }
        public double ElapsedSeconds { get; set; }

        public string Speed { get; set; } = "-";
        public double CurrentFps { get; set; } = 0;
        public string CurrentTimeStr { get; set; } = "-";
        public string ErrorMessage { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? CompletedAt { get; set; }

        public string FormattedInputSize => Helpers.FileSizeHelper.FormatBytes(InputSizeBytes);
        public string ProgressPercentageString => $"{ProgressPercentage:0.0}%";
        public string SettingsSummary => $"{Settings.VideoCodec} (CRF {Settings.Crf}), {Settings.Preset}, {Settings.AudioCodec}";

        public string StatusDisplay => Status switch
        {
            QueueStatus.Waiting => "⏳ Waiting",
            QueueStatus.Processing => $"⚡ {ProgressPercentage:0.0}% ({Speed})",
            QueueStatus.Completed => "✓ Completed",
            QueueStatus.Failed => "❌ Failed",
            QueueStatus.Cancelled => "⏹ Cancelled",
            QueueStatus.Paused => "⏸ Paused",
            _ => Status.ToString()
        };
    }
}
