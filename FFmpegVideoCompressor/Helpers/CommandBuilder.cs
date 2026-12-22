using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Helpers
{
    public static class CommandBuilder
    {
        private static readonly Regex ResolutionRegex = new(@"(\d+)\s*[xX:]\s*(\d+)", RegexOptions.Compiled);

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
            string res = settings.Resolution?.Trim() ?? "Original";
            if (string.IsNullOrWhiteSpace(res) || res.StartsWith("Original", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            int targetWidth = 0;
            int targetHeight = 0;

            if (res.Equals("Custom", StringComparison.OrdinalIgnoreCase))
            {
                targetWidth = settings.CustomWidth ?? -2;
                targetHeight = settings.CustomHeight ?? -2;
            }
            else
            {
                // Match patterns like "1080x1920", "1920x1080 (YouTube 1080p)", "720x1280 (Shorts)", etc.
                var match = ResolutionRegex.Match(res);
                if (match.Success && int.TryParse(match.Groups[1].Value, out int w) && int.TryParse(match.Groups[2].Value, out int h))
                {
                    targetWidth = w;
                    targetHeight = h;
                }
            }

            if (targetWidth <= 0 && targetHeight <= 0)
                return string.Empty;

            // Single dimension custom scaling
            if (targetWidth <= 0 && targetHeight > 0) return $"scale=-2:{targetHeight},setsar=1";
            if (targetHeight <= 0 && targetWidth > 0) return $"scale={targetWidth}:-2,setsar=1";

            string scaleMode = settings.ScaleMode?.ToLowerInvariant() ?? "crop";

            if (scaleMode.Contains("left"))
            {
                // Crop to fill focusing on the left side
                return $"scale={targetWidth}:{targetHeight}:force_original_aspect_ratio=increase,crop={targetWidth}:{targetHeight}:0:(ih-{targetHeight})/2,setsar=1";
            }
            else if (scaleMode.Contains("right"))
            {
                // Crop to fill focusing on the right side
                return $"scale={targetWidth}:{targetHeight}:force_original_aspect_ratio=increase,crop={targetWidth}:{targetHeight}:(iw-{targetWidth}):(ih-{targetHeight})/2,setsar=1";
            }
            else if (scaleMode.Contains("crop") || scaleMode.Contains("fill") || scaleMode.Contains("full"))
            {
                // Full screen center crop (Ideal for 9:16 YouTube Shorts / TikTok filling 100% of the screen without bars)
                return $"scale={targetWidth}:{targetHeight}:force_original_aspect_ratio=increase,crop={targetWidth}:{targetHeight}:(iw-{targetWidth})/2:(ih-{targetHeight})/2,setsar=1";
            }
            else if (scaleMode.Contains("blur") || scaleMode.Contains("bg"))
            {
                // Blurred Background for Shorts / Landscape transformation
                return $"split[main][bg];[bg]scale={targetWidth}:{targetHeight}:force_original_aspect_ratio=increase,crop={targetWidth}:{targetHeight},boxblur=25:5[blurred];[main]scale={targetWidth}:{targetHeight}:force_original_aspect_ratio=decrease[fg];[blurred][fg]overlay=(W-w)/2:(H-h)/2,setsar=1";
            }
            else if (scaleMode.Contains("stretch") || scaleMode.Contains("direct"))
            {
                // Exact stretch / direct scale
                return $"scale={targetWidth}:{targetHeight},setsar=1";
            }
            else
            {
                // Default "Fit" with padding (Letterbox/Pillarbox with black bars, keeps original aspect ratio)
                return $"scale={targetWidth}:{targetHeight}:force_original_aspect_ratio=decrease,pad={targetWidth}:{targetHeight}:(ow-iw)/2:(oh-ih)/2,setsar=1";
            }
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
