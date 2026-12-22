using System;

namespace FFmpegVideoCompressor.Models
{
    public class AppSettings
    {
        public string FFmpegPath { get; set; } = string.Empty;
        public string FFprobePath { get; set; } = string.Empty;
        public string DefaultOutputFolder { get; set; } = string.Empty;
        
        public string DefaultVideoCodec { get; set; } = "libx264";
        public string DefaultHwAccel { get; set; } = "CPU";
        public int DefaultCrf { get; set; } = 22;
        public string DefaultPreset { get; set; } = "slow";
        public string DefaultAudioCodec { get; set; } = "AAC";
        public string DefaultAudioBitrate { get; set; } = "160k";
        public string DefaultContainer { get; set; } = "MP4";
        
        public bool EnableFastStart { get; set; } = true;
        public bool DeleteIncompleteOutput { get; set; } = true;
        public string Theme { get; set; } = "System";
        public int MaxConcurrentJobs { get; set; } = 1;
        public bool SaveHistoryToDb { get; set; } = true;
        public bool AutoResumePendingQueue { get; set; } = true;
        public string Language { get; set; } = "Arabic";
    }
}
