namespace FFmpegVideoCompressor.Models
{
    /// <summary>
    /// Immutable definition for built-in quick compression presets.
    /// </summary>
    public sealed record CompressionPreset(
        string Id,
        string DisplayLabel,
        string VideoCodec,
        string HwAccel,
        int Crf,
        string SpeedPreset,
        string Resolution,
        string ScaleMode,
        string AudioCodec,
        string AudioBitrate,
        string ContainerFormat,
        bool FastStart = true)
    {
        public static readonly CompressionPreset YouTube1080p = new(
            "youtube_1080p", "YouTube 1080p (16:9)",
            "libx264", "CPU", 20, "medium", "1920x1080", "Fit (Letterbox/Pillarbox)",
            "AAC", "192k", "MP4");

        public static readonly CompressionPreset YouTubeShorts = new(
            "youtube_shorts", "YouTube Shorts 1080x1920 (9:16)",
            "libx264", "CPU", 20, "medium", "1080x1920", "Full Screen (Crop to Fill)",
            "AAC", "192k", "MP4");

        public static readonly CompressionPreset HighQuality = new(
            "high_quality", "High Quality (H.265 CRF 18)",
            "libx265", "CPU", 18, "slow", "Original", "Fit (Letterbox/Pillarbox)",
            "AAC", "192k", "MP4");

        public static readonly CompressionPreset SmallFile = new(
            "small_file", "Small File (H.265 CRF 26)",
            "libx265", "CPU", 26, "slow", "Original", "Fit (Letterbox/Pillarbox)",
            "AAC", "128k", "MP4");

        public static readonly CompressionPreset FastEncode = new(
            "fast_encode", "Fast Encode (H.264 Fast)",
            "libx264", "CPU", 23, "fast", "Original", "Fit (Letterbox/Pillarbox)",
            "AAC", "128k", "MP4");

        public static readonly CompressionPreset InstagramSquare = new(
            "instagram_square", "Instagram Square 1080x1080 (1:1)",
            "libx264", "CPU", 20, "medium", "1080x1080", "Fit (Letterbox/Pillarbox)",
            "AAC", "160k", "MP4");
    }
}
