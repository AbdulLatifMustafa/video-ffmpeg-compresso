using System;
using System.Collections.Generic;

namespace FFmpegVideoCompressor.Models
{
    public class FFmpegCapabilities
    {
        public bool IsAvailable { get; set; } = false;
        public string FFmpegVersion { get; set; } = "Not detected";
        public string FFmpegPath { get; set; } = string.Empty;
        public string FFprobePath { get; set; } = string.Empty;

        public HashSet<string> VideoEncoders { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> AudioEncoders { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> HardwareAccelerators { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Formats { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Filters { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        // Hardware Encoders detected
        public bool HasNvencH264 => VideoEncoders.Contains("h264_nvenc");
        public bool HasNvencHevc => VideoEncoders.Contains("hevc_nvenc");
        public bool HasNvencAv1 => VideoEncoders.Contains("av1_nvenc");

        public bool HasQsvH264 => VideoEncoders.Contains("h264_qsv");
        public bool HasQsvHevc => VideoEncoders.Contains("hevc_qsv");
        public bool HasQsvAv1 => VideoEncoders.Contains("av1_qsv");

        public bool HasAmfH264 => VideoEncoders.Contains("h264_amf");
        public bool HasAmfHevc => VideoEncoders.Contains("hevc_amf");
        public bool HasAmfAv1 => VideoEncoders.Contains("av1_amf");

        // Software Encoders detected
        public bool HasLibx264 => VideoEncoders.Contains("libx264");
        public bool HasLibx265 => VideoEncoders.Contains("libx265");
        public bool HasVp9 => VideoEncoders.Contains("libvpx-vp9");
        public bool HasAv1 => VideoEncoders.Contains("libaom-av1") || VideoEncoders.Contains("libsvtav1");
        public bool HasMpeg4 => VideoEncoders.Contains("mpeg4");

        // Audio Encoders detected
        public bool HasAac => AudioEncoders.Contains("aac");
        public bool HasMp3 => AudioEncoders.Contains("libmp3lame") || AudioEncoders.Contains("mp3");
        public bool HasOpus => AudioEncoders.Contains("libopus");
        public bool HasVorbis => AudioEncoders.Contains("libvorbis");

        public bool HasEncoder(string encoderName)
        {
            return VideoEncoders.Contains(encoderName) || AudioEncoders.Contains(encoderName);
        }
    }
}
