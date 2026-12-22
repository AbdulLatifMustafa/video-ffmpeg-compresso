using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FFmpegVideoCompressor.Helpers;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Services
{
    public class FFprobeService
    {
        private readonly string _ffprobePath;

        public FFprobeService(string ffprobePath)
        {
            _ffprobePath = ffprobePath;
        }

        public async Task<VideoInfo?> GetVideoInfoAsync(string filePath, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(_ffprobePath) || !File.Exists(_ffprobePath))
            {
                throw new FileNotFoundException("ffprobe.exe was not found. Please configure the FFmpeg path in Settings.", _ffprobePath);
            }

            var fileInfo = new FileInfo(filePath);
            var videoInfo = new VideoInfo
            {
                FilePath = filePath,
                FileSizeBytes = fileInfo.Length
            };

            string args = $"-v quiet -print_format json -show_format -show_streams \"{filePath}\"";
            var result = await ProcessHelper.ExecuteAsync(_ffprobePath, args, 20000, cancellationToken);

            if (!result.Success || string.IsNullOrWhiteSpace(result.StandardOutput))
            {
                return videoInfo;
            }

            try
            {
                using var doc = JsonDocument.Parse(result.StandardOutput);
                var root = doc.RootElement;

                // Format section for overall duration and bitrate
                if (root.TryGetProperty("format", out var formatProp))
                {
                    if (formatProp.TryGetProperty("duration", out var durProp))
                    {
                        if (double.TryParse(durProp.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out double durSec))
                        {
                            videoInfo.Duration = TimeSpan.FromSeconds(durSec);
                        }
                    }

                    if (formatProp.TryGetProperty("bit_rate", out var bitProp))
                    {
                        if (long.TryParse(bitProp.GetString(), out long bitrate))
                        {
                            videoInfo.Bitrate = bitrate;
                        }
                    }
                }

                // Streams section for video & audio details
                if (root.TryGetProperty("streams", out var streamsProp) && streamsProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var stream in streamsProp.EnumerateArray())
                    {
                        string codecType = stream.TryGetProperty("codec_type", out var typeProp) ? typeProp.GetString() ?? "" : "";

                        if (codecType.Equals("video", StringComparison.OrdinalIgnoreCase) && videoInfo.Width == 0)
                        {
                            // Skip embedded cover art streams (e.g., attached album art in MP4/MKV)
                            if (IsAttachedPicture(stream))
                                continue;

                            if (stream.TryGetProperty("codec_name", out var codecProp))
                                videoInfo.VideoCodec = codecProp.GetString() ?? "Unknown";

                            videoInfo.Width = TryGetInt(stream, "width");
                            videoInfo.Height = TryGetInt(stream, "height");

                            if (stream.TryGetProperty("pix_fmt", out var pixProp))
                                videoInfo.PixelFormat = pixProp.GetString() ?? "Unknown";

                            // Parse r_frame_rate first; fall back to avg_frame_rate when r_frame_rate is empty or "0/0"
                            double fps = stream.TryGetProperty("r_frame_rate", out var rFpsProp)
                                ? ParseFraction(rFpsProp.GetString() ?? "")
                                : 0;
                            if (fps <= 0 && stream.TryGetProperty("avg_frame_rate", out var avgFpsProp))
                                fps = ParseFraction(avgFpsProp.GetString() ?? "");

                            videoInfo.Fps = fps;

                            if (videoInfo.Duration == TimeSpan.Zero && stream.TryGetProperty("duration", out var streamDurProp))
                            {
                                if (double.TryParse(streamDurProp.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out double sDurSec))
                                {
                                    videoInfo.Duration = TimeSpan.FromSeconds(sDurSec);
                                }
                            }
                        }
                        else if (codecType.Equals("audio", StringComparison.OrdinalIgnoreCase) && videoInfo.AudioCodec == "None")
                        {
                            if (stream.TryGetProperty("codec_name", out var aCodecProp))
                                videoInfo.AudioCodec = aCodecProp.GetString() ?? "Unknown";

                            videoInfo.AudioSampleRate = TryGetInt(stream, "sample_rate");
                            videoInfo.AudioChannels = TryGetInt(stream, "channels");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LoggerService.Instance.Error($"FFprobe JSON parsing error for '{filePath}'.", ex);
            }

            return videoInfo;
        }

        private static bool IsAttachedPicture(JsonElement stream)
        {
            return stream.TryGetProperty("disposition", out var disp) &&
                   disp.TryGetProperty("attached_pic", out var pic) &&
                   TryGetInt(disp, "attached_pic") == 1;
        }

        private static int TryGetInt(JsonElement element, string propertyName)
        {
            if (!element.TryGetProperty(propertyName, out var prop)) return 0;

            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out int num))
                return num;

            if (prop.ValueKind == JsonValueKind.String && int.TryParse(prop.GetString(), out int parsed))
                return parsed;

            return 0;
        }

        private static double ParseFraction(string fraction)
        {
            if (string.IsNullOrWhiteSpace(fraction)) return 0;
            var parts = fraction.Split('/');
            if (parts.Length == 2 && 
                double.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out double num) && 
                double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out double den) && 
                den != 0)
            {
                return num / den;
            }

            if (double.TryParse(fraction, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
            {
                return val;
            }

            return 0;
        }
    }
}
