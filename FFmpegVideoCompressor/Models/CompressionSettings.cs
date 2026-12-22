using System;
using System.IO;

namespace FFmpegVideoCompressor.Models
{
    public class CompressionSettings
    {
        // Video Settings
        public string VideoCodec { get; set; } = "libx264";
        public string HwAccel { get; set; } = "CPU"; // "CPU", "NVIDIA NVENC", "Intel QSV", "AMD AMF", "Auto"
        public int Crf { get; set; } = 22;
        public string Preset { get; set; } = "slow";
        public string Tune { get; set; } = "None";
        public string PixelFormat { get; set; } = "yuv420p";
        public string Resolution { get; set; } = "Original";
        public string ScaleMode { get; set; } = "Fit"; // "Fit", "Crop", "BlurBg", "Stretch"
        public int? CustomWidth { get; set; }
        public int? CustomHeight { get; set; }
        public string Fps { get; set; } = "Original";
        public double? CustomFps { get; set; }

        // Audio Settings
        public string AudioCodec { get; set; } = "AAC"; // AAC, MP3, Opus, Vorbis, Copy, Disable Audio
        public string AudioBitrate { get; set; } = "160k";
        public string AudioSampleRate { get; set; } = "Original";

        // Output Settings
        public string ContainerFormat { get; set; } = "MP4"; // MP4, MKV, WebM, MOV, AVI
        public string OutputFolder { get; set; } = string.Empty;
        public string OutputFileName { get; set; } = string.Empty;

        // Extra Options
        public string AdditionalArguments { get; set; } = string.Empty;
        public bool EnableFastStart { get; set; } = true;
        public bool TwoPass { get; set; } = false;

        public string GetFullOutputPath()
        {
            if (string.IsNullOrWhiteSpace(OutputFolder) || string.IsNullOrWhiteSpace(OutputFileName))
                return string.Empty;

            string safeContainer = string.IsNullOrWhiteSpace(ContainerFormat) ? "mp4" : ContainerFormat.Trim().ToLowerInvariant();
            string ext = "." + safeContainer;
            string fileNameWithExt = OutputFileName;
            if (!fileNameWithExt.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                string baseName = Path.GetFileNameWithoutExtension(fileNameWithExt);
                fileNameWithExt = baseName + ext;
            }

            return Path.Combine(OutputFolder, fileNameWithExt);
        }

        public CompressionSettings Clone()
        {
            return (CompressionSettings)this.MemberwiseClone();
        }
    }
}
