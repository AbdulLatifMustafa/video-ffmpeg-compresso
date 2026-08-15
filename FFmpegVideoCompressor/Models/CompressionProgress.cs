using System;

namespace FFmpegVideoCompressor.Models
{
    public class CompressionProgress
    {
        public double Percentage { get; set; }
        public TimeSpan CurrentTime { get; set; }
        public TimeSpan TotalTime { get; set; }
        public double Fps { get; set; }
        public string Speed { get; set; } = string.Empty;
        public long Frame { get; set; }
        public string Bitrate { get; set; } = string.Empty;
        public string RawLogLine { get; set; } = string.Empty;

        public string FormattedCurrentTime => CurrentTime.TotalHours >= 1
            ? CurrentTime.ToString(@"hh\:mm\:ss")
            : CurrentTime.ToString(@"mm\:ss");

        public string FormattedTotalTime => TotalTime.TotalHours >= 1
            ? TotalTime.ToString(@"hh\:mm\:ss")
            : TotalTime.ToString(@"mm\:ss");

        public string StatusSummary => 
            $"Progress: {Percentage:0.0}% | Time: {FormattedCurrentTime} / {FormattedTotalTime} | Speed: {Speed} | FPS: {Fps:0}";
    }

    public class CompressionResult
    {
        public bool Success { get; set; }
        public bool Cancelled { get; set; }
        public string InputFilePath { get; set; } = string.Empty;
        public string OutputFilePath { get; set; } = string.Empty;
        public long InputSizeBytes { get; set; }
        public long OutputSizeBytes { get; set; }
        public long SavedBytes => Math.Max(0, InputSizeBytes - OutputSizeBytes);
        
        public double ReductionPercentage => InputSizeBytes > 0
            ? ((double)SavedBytes / InputSizeBytes) * 100.0
            : 0;

        public TimeSpan Duration { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
    }

    public class PresetItem
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public CompressionSettings Settings { get; set; } = new();

        public override string ToString() => Name;
    }
}
