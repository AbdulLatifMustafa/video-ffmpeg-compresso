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
                            if (stream.TryGetProperty("codec_name", out var codecProp))
                                videoInfo.VideoCodec = codecProp.GetString() ?? "Unknown";

                            if (stream.TryGetProperty("width", out var wProp))
                                videoInfo.Width = wProp.GetInt32();

                            if (stream.TryGetProperty("height", out var hProp))
                                videoInfo.Height = hProp.GetInt32();

                            if (stream.TryGetProperty("pix_fmt", out var pixProp))
                                videoInfo.PixelFormat = pixProp.GetString() ?? "Unknown";

                            // Frame rate parsing (r_frame_rate or avg_frame_rate e.g. "30000/1001" or "60/1")
                            string fpsStr = "";
                            if (stream.TryGetProperty("r_frame_rate", out var rFpsProp))
                                fpsStr = rFpsProp.GetString() ?? "";
                            if (string.IsNullOrWhiteSpace(fpsStr) && stream.TryGetProperty("avg_frame_rate", out var avgFpsProp))
                                fpsStr = avgFpsProp.GetString() ?? "";

                            videoInfo.Fps = ParseFraction(fpsStr);

                            // If format duration was missing, check stream duration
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

                            if (stream.TryGetProperty("sample_rate", out var sampleProp))
                            {
                                if (int.TryParse(sampleProp.GetString(), out int sr))
                                    videoInfo.AudioSampleRate = sr;
                            }

                            if (stream.TryGetProperty("channels", out var chanProp))
                                videoInfo.AudioChannels = chanProp.GetInt32();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FFprobeService] JSON parsing error: {ex.Message}");
            }

            return videoInfo;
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
