using System;
using System.IO;
using FFmpegVideoCompressor.Services;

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

    public class QueueItem : ObservableObject
    {
        private QueueStatus _status = QueueStatus.Waiting;
        private double _progressPercentage;
        private string _speed = "-";
        private long _inputSizeBytes;

        public long Id { get; set; }
        public string InputFilePath { get; set; } = string.Empty;
        public string OutputFilePath { get; set; } = string.Empty;
        public string FileName => Path.GetFileName(InputFilePath);

        public VideoInfo? VideoInfo { get; set; }
        public CompressionSettings Settings { get; set; } = new();

        public QueueStatus Status
        {
            get => _status;
            set
            {
                if (SetProperty(ref _status, value))
                    OnPropertyChanged(nameof(StatusDisplay));
            }
        }

        public double ProgressPercentage
        {
            get => _progressPercentage;
            set
            {
                if (Math.Abs(_progressPercentage - value) > 0.05)
                {
                    _progressPercentage = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(ProgressPercentageString));
                    OnPropertyChanged(nameof(StatusDisplay));
                }
            }
        }

        public long InputSizeBytes
        {
            get => _inputSizeBytes;
            set
            {
                if (SetProperty(ref _inputSizeBytes, value))
                    OnPropertyChanged(nameof(FormattedInputSize));
            }
        }

        public long OutputSizeBytes { get; set; }
        public double DurationSeconds { get; set; }
        public double ElapsedSeconds { get; set; }

        public string Speed
        {
            get => _speed;
            set
            {
                if (SetProperty(ref _speed, value))
                    OnPropertyChanged(nameof(StatusDisplay));
            }
        }

        public double CurrentFps { get; set; }
        public string CurrentTimeStr { get; set; } = "-";
        public string ErrorMessage { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? CompletedAt { get; set; }

        public string FormattedInputSize => Helpers.FileSizeHelper.FormatBytes(InputSizeBytes);
        public string ProgressPercentageString => $"{ProgressPercentage:0.0}%";
        public string SettingsSummary => $"{Settings.VideoCodec} (CRF {Settings.Crf}), {Settings.Preset}, {Settings.AudioCodec}";

        public string StatusDisplay => Status switch
        {
            QueueStatus.Waiting => LocalizationService.Instance.Get("StatusWaiting", "Waiting"),
            QueueStatus.Processing => $"{LocalizationService.Instance.Get("StatusProcessing", "Processing")} {ProgressPercentage:0.0}% ({Speed})",
            QueueStatus.Completed => LocalizationService.Instance.Get("StatusCompleted", "Completed"),
            QueueStatus.Failed => LocalizationService.Instance.Get("StatusFailed", "Failed"),
            QueueStatus.Cancelled => LocalizationService.Instance.Get("StatusCancelled", "Cancelled"),
            QueueStatus.Paused => LocalizationService.Instance.Get("StatusPaused", "Paused"),
            _ => Status.ToString()
        };

        public void NotifyLocalizationChanged() => OnPropertyChanged(nameof(StatusDisplay));
    }
}
