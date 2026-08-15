using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Helpers
{
    public static class CommandBuilder
    {
        public static string BuildArguments(string inputPath, string outputPath, CompressionSettings settings, bool includeProgress = false)
        {
            var args = new List<string>();

            // Overwrite without prompting during automation
            args.Add("-y");

            // Hardware acceleration input option if applicable
            string hwAccelOption = GetHwAccelInputOption(settings.HwAccel);
            if (!string.IsNullOrWhiteSpace(hwAccelOption))
            {
                args.Add(hwAccelOption);
            }

            // Input file
            args.Add("-i");
            args.Add($"\"{inputPath}\"");

            // Video codec selection (accounting for HW Accel)
            string actualVideoCodec = ResolveVideoCodec(settings);
            args.Add("-c:v");
            args.Add(actualVideoCodec);

            // Preset & Rate Control (CRF / CQ)
            ApplyPresetAndRateControl(args, actualVideoCodec, settings);

            // Tune (if supported and specified)
            if (!string.IsNullOrWhiteSpace(settings.Tune) && 
                !settings.Tune.Equals("None", StringComparison.OrdinalIgnoreCase) && 
                IsTuneSupported(actualVideoCodec))
            {
                args.Add("-tune");
                args.Add(settings.Tune.ToLowerInvariant());
            }

            // Pixel format
            if (!string.IsNullOrWhiteSpace(settings.PixelFormat) && 
                !settings.PixelFormat.Equals("Auto", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-pix_fmt");
                args.Add(settings.PixelFormat);
            }

            // Video Filters (Resolution Scaling, etc.)
            string videoFilter = BuildVideoFilter(settings);
            if (!string.IsNullOrWhiteSpace(videoFilter))
            {
                args.Add("-vf");
                args.Add($"\"{videoFilter}\"");
            }

            // FPS
            string fpsArg = BuildFpsArgument(settings);
            if (!string.IsNullOrWhiteSpace(fpsArg))
            {
                args.Add("-r");
                args.Add(fpsArg);
            }

            // Audio settings
            ApplyAudioSettings(args, settings);

            // Fast Start for Web Streaming (MP4/MOV)
            bool isMp4OrMov = settings.ContainerFormat.Equals("MP4", StringComparison.OrdinalIgnoreCase) ||
                              settings.ContainerFormat.Equals("MOV", StringComparison.OrdinalIgnoreCase) ||
                              outputPath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                              outputPath.EndsWith(".mov", StringComparison.OrdinalIgnoreCase);

            string additional = settings.AdditionalArguments?.Trim() ?? string.Empty;

            if (settings.EnableFastStart && isMp4OrMov)
            {
                if (!additional.Contains("faststart", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("-movflags");
                    args.Add("+faststart");
                }
            }

            // Additional Custom Arguments
            if (!string.IsNullOrWhiteSpace(additional))
            {
                args.Add(additional);
            }

            // Progress tracking for real-time parser
            if (includeProgress)
            {
                args.Add("-progress");
                args.Add("pipe:1");
                args.Add("-nostats");
            }

            // Output file
            args.Add($"\"{outputPath}\"");

            return string.Join(" ", args);
        }

        public static string BuildPreviewCommand(string inputPath, string outputPath, CompressionSettings settings)
        {
            string inp = string.IsNullOrWhiteSpace(inputPath) ? "input.mp4" : inputPath;
            string outp = string.IsNullOrWhiteSpace(outputPath) ? "output." + settings.ContainerFormat.ToLowerInvariant() : outputPath;

            string args = BuildArguments(inp, outp, settings, false);
            return $"ffmpeg {args}";
        }

        private static string ResolveVideoCodec(CompressionSettings settings)
        {
            string baseCodec = settings.VideoCodec.ToLowerInvariant();
            string hw = settings.HwAccel?.Trim() ?? "CPU";

            if (hw.Equals("NVIDIA NVENC", StringComparison.OrdinalIgnoreCase))
            {
                if (baseCodec.Contains("264")) return "h264_nvenc";
                if (baseCodec.Contains("265") || baseCodec.Contains("hevc")) return "hevc_nvenc";
                if (baseCodec.Contains("av1")) return "av1_nvenc";
            }
            else if (hw.Equals("Intel QSV", StringComparison.OrdinalIgnoreCase))
            {
                if (baseCodec.Contains("264")) return "h264_qsv";
                if (baseCodec.Contains("265") || baseCodec.Contains("hevc")) return "hevc_qsv";
                if (baseCodec.Contains("av1")) return "av1_qsv";
            }
            else if (hw.Equals("AMD AMF", StringComparison.OrdinalIgnoreCase))
            {
                if (baseCodec.Contains("264")) return "h264_amf";
                if (baseCodec.Contains("265") || baseCodec.Contains("hevc")) return "hevc_amf";
                if (baseCodec.Contains("av1")) return "av1_amf";
            }

            return settings.VideoCodec;
        }

        private static string GetHwAccelInputOption(string hwAccel)
        {
            return hwAccel?.ToUpperInvariant() switch
            {
                "NVIDIA NVENC" => "-hwaccel cuda",
                "INTEL QSV" => "-hwaccel qsv",
                "AMD AMF" => "-hwaccel d3d11va",
                "AUTO" => "-hwaccel auto",
                _ => string.Empty
            };
        }

        private static void ApplyPresetAndRateControl(List<string> args, string codec, CompressionSettings settings)
        {
            string lowCodec = codec.ToLowerInvariant();
            bool isNvenc = lowCodec.Contains("nvenc");
            bool isQsv = lowCodec.Contains("qsv");
            bool isAmf = lowCodec.Contains("amf");

            if (isNvenc)
            {
                // NVENC preset
                string nvPreset = settings.Preset.ToLowerInvariant() switch
                {
                    "ultrafast" or "superfast" => "p1",
                    "veryfast" or "faster" => "p2",
                    "fast" => "p3",
                    "medium" => "p4",
                    "slow" => "p5",
                    "slower" => "p6",
                    "veryslow" or "placebo" => "p7",
                    _ => settings.Preset
                };
                args.Add("-preset");
                args.Add(nvPreset);

                // NVENC CRF equivalent: -cq / -rc vbr
                args.Add("-rc");
                args.Add("vbr");
                args.Add("-cq");
                args.Add(settings.Crf.ToString());
            }
            else if (isQsv)
            {
                args.Add("-preset");
                args.Add(settings.Preset.ToLowerInvariant() switch
                {
                    "ultrafast" or "superfast" or "veryfast" => "veryfast",
                    "faster" or "fast" => "fast",
                    "medium" => "medium",
                    "slow" or "slower" => "slow",
                    "veryslow" or "placebo" => "veryslow",
                    _ => "medium"
                });

                args.Add("-global_quality");
                args.Add(settings.Crf.ToString());
            }
            else if (isAmf)
            {
                args.Add("-quality");
                args.Add(settings.Preset.ToLowerInvariant() switch
                {
                    "ultrafast" or "superfast" or "veryfast" or "faster" => "speed",
                    "fast" or "medium" => "balanced",
                    _ => "quality"
                });

                args.Add("-rc");
                args.Add("cqp");
                args.Add("-qp_i");
                args.Add(settings.Crf.ToString());
                args.Add("-qp_p");
                args.Add(settings.Crf.ToString());
            }
            else
            {
                // Software Encoders (libx264, libx265, libvpx, libaom, mpeg4)
                if (lowCodec.Contains("libx264") || lowCodec.Contains("libx265"))
                {
                    args.Add("-preset");
                    args.Add(settings.Preset.ToLowerInvariant());
                    args.Add("-crf");
                    args.Add(settings.Crf.ToString());
                }
                else if (lowCodec.Contains("vp9"))
                {
                    args.Add("-crf");
                    args.Add(settings.Crf.ToString());
                    args.Add("-b:v");
                    args.Add("0");
                }
                else if (lowCodec.Contains("libaom-av1") || lowCodec.Contains("libsvtav1"))
                {
                    args.Add("-crf");
                    args.Add(settings.Crf.ToString());
                    args.Add("-b:v");
                    args.Add("0");
                }
                else if (lowCodec.Contains("mpeg4"))
                {
                    args.Add("-qscale:v");
                    int qscale = Math.Max(1, Math.Min(31, (int)Math.Round(settings.Crf * 31.0 / 51.0)));
                    args.Add(qscale.ToString());
                }
                else
                {
                    args.Add("-crf");
                    args.Add(settings.Crf.ToString());
                }
            }
        }

        private static bool IsTuneSupported(string codec)
        {
            string low = codec.ToLowerInvariant();
            return low.Contains("libx264") || low.Contains("libx265") || low.Contains("nvenc");
        }

        private static string BuildVideoFilter(CompressionSettings settings)
        {
            string res = settings.Resolution;
            if (string.IsNullOrWhiteSpace(res) || res.Equals("Original", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            if (res.Equals("Custom", StringComparison.OrdinalIgnoreCase))
            {
                int w = settings.CustomWidth ?? -2;
                int h = settings.CustomHeight ?? -2;
                if (w > 0 && h > 0) return $"scale={w}:{h}";
                if (w > 0) return $"scale={w}:-2";
                if (h > 0) return $"scale=-2:{h}";
                return string.Empty;
            }

            // e.g. "1920x1080"
            var parts = res.Split('x');
            if (parts.Length == 2 && int.TryParse(parts[0], out int width) && int.TryParse(parts[1], out int height))
            {
                return $"scale={width}:{height}";
            }

            return string.Empty;
        }

        private static string BuildFpsArgument(CompressionSettings settings)
        {
            if (string.IsNullOrWhiteSpace(settings.Fps) || settings.Fps.Equals("Original", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            if (settings.Fps.Equals("Custom", StringComparison.OrdinalIgnoreCase))
            {
                if (settings.CustomFps.HasValue && settings.CustomFps.Value > 0)
                    return settings.CustomFps.Value.ToString("0.##");
                return string.Empty;
            }

            return settings.Fps;
        }

        private static void ApplyAudioSettings(List<string> args, CompressionSettings settings)
        {
            string codecChoice = settings.AudioCodec?.Trim() ?? "AAC";

            if (codecChoice.Equals("Disable Audio", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-an");
                return;
            }

            if (codecChoice.Equals("Copy", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-c:a");
                args.Add("copy");
                return;
            }

            string actualAudioCodec = codecChoice.ToUpperInvariant() switch
            {
                "AAC" => "aac",
                "MP3" => "libmp3lame",
                "OPUS" => "libopus",
                "VORBIS" => "libvorbis",
                _ => "aac"
            };

            args.Add("-c:a");
            args.Add(actualAudioCodec);

            // Audio Bitrate
            if (!string.IsNullOrWhiteSpace(settings.AudioBitrate))
            {
                args.Add("-b:a");
                args.Add(settings.AudioBitrate);
            }

            // Audio Sample Rate
            if (!string.IsNullOrWhiteSpace(settings.AudioSampleRate) && 
                !settings.AudioSampleRate.Equals("Original", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-ar");
                args.Add(settings.AudioSampleRate);
            }
        }
    }
}
