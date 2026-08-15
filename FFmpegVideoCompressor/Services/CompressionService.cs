using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using FFmpegVideoCompressor.Helpers;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Services
{
    public class CompressionService
    {
        private readonly string _ffmpegPath;

        public event Action<CompressionProgress>? ProgressUpdated;
        public event Action<string>? LogReceived;

        public CompressionService(string ffmpegPath)
        {
            _ffmpegPath = ffmpegPath;
        }

        public async Task<CompressionResult> CompressAsync(
            string inputPath, 
            string outputPath, 
            CompressionSettings settings, 
            VideoInfo? videoInfo, 
            bool deleteIncompleteOnCancel = true,
            CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new CompressionResult
            {
                InputFilePath = inputPath,
                OutputFilePath = outputPath
            };

            // Basic validations
            if (!File.Exists(inputPath))
            {
                result.Success = false;
                result.ErrorMessage = $"Input file not found: {inputPath}";
                return result;
            }

            if (!File.Exists(_ffmpegPath))
            {
                result.Success = false;
                result.ErrorMessage = $"FFmpeg executable not found at: {_ffmpegPath}";
                return result;
            }

            try
            {
                var inputFi = new FileInfo(inputPath);
                result.InputSizeBytes = inputFi.Length;

                string? outDir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrWhiteSpace(outDir) && !Directory.Exists(outDir))
                {
                    Directory.CreateDirectory(outDir);
                }

                // Check free disk space if possible
                if (!string.IsNullOrWhiteSpace(outDir))
                {
                    var drive = new DriveInfo(Path.GetPathRoot(outDir) ?? "C:\\");
                    if (drive.IsReady && drive.AvailableFreeSpace < 50 * 1024 * 1024) // < 50MB
                    {
                        result.Success = false;
                        result.ErrorMessage = "Insufficient disk space on the target drive.";
                        return result;
                    }
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"Pre-compression validation error: {ex.Message}";
                return result;
            }

            // Build arguments with progress pipe
            string arguments = CommandBuilder.BuildArguments(inputPath, outputPath, settings, includeProgress: true);

            LogReceived?.Invoke($"[INFO] Starting compression: {Path.GetFileName(inputPath)}");
            LogReceived?.Invoke($"[CMD] ffmpeg {arguments}");

            var progress = new CompressionProgress
            {
                TotalTime = videoInfo?.Duration ?? TimeSpan.Zero
            };

            var errorLog = new StringBuilder();
            bool isCancelled = false;

            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = _ffmpegPath,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            // Stderr captures human logs and errors
            process.ErrorDataReceived += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                {
                    errorLog.AppendLine(e.Data);
                    LogReceived?.Invoke(e.Data);
                    ParseStderrFallback(e.Data, progress, videoInfo);
                }
            };

            // Stdout captures machine-readable -progress pipe:1
            process.OutputDataReceived += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                {
                    ParseProgressPipe(e.Data, progress, videoInfo);
                }
            };

            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                var tcs = new TaskCompletionSource<bool>();
                using var reg = cancellationToken.Register(() =>
                {
                    isCancelled = true;
                    LogReceived?.Invoke("[WARN] Cancellation requested. Terminating FFmpeg process...");
                    ProcessHelper.SafeKillProcess(process);
                    tcs.TrySetCanceled();
                });

                var processWaitTask = Task.Run(() => process.WaitForExit());
                var completedTask = await Task.WhenAny(processWaitTask, tcs.Task);

                stopwatch.Stop();
                result.Duration = stopwatch.Elapsed;

                if (isCancelled || cancellationToken.IsCancellationRequested)
                {
                    result.Success = false;
                    result.Cancelled = true;
                    result.ErrorMessage = "Compression cancelled by user.";
                    LogReceived?.Invoke("[WARN] Compression was cancelled.");

                    if (deleteIncompleteOnCancel && File.Exists(outputPath))
                    {
                        try
                        {
                            File.Delete(outputPath);
                            LogReceived?.Invoke("[INFO] Deleted incomplete output file.");
                        }
                        catch { }
                    }
                    return result;
                }

                if (process.ExitCode == 0 && File.Exists(outputPath))
                {
                    var outFi = new FileInfo(outputPath);
                    result.OutputSizeBytes = outFi.Length;
                    result.Success = true;

                    // Update progress to 100%
                    progress.Percentage = 100;
                    progress.CurrentTime = progress.TotalTime;
                    ProgressUpdated?.Invoke(progress);

                    LogReceived?.Invoke($"[SUCCESS] Compression finished successfully in {stopwatch.Elapsed:mm\\:ss}!");
                    LogReceived?.Invoke($"[STATS] Input: {FileSizeHelper.FormatBytes(result.InputSizeBytes)} | Output: {FileSizeHelper.FormatBytes(result.OutputSizeBytes)} | Saved: {FileSizeHelper.FormatBytes(result.SavedBytes)} ({result.ReductionPercentage:0.0}%)");
                }
                else
                {
                    result.Success = false;
                    string errSummary = ExtractKeyErrorMessage(errorLog.ToString());
                    result.ErrorMessage = string.IsNullOrWhiteSpace(errSummary) 
                        ? $"FFmpeg exited with error code {process.ExitCode}." 
                        : errSummary;

                    LogReceived?.Invoke($"[ERROR] FFmpeg failed with exit code {process.ExitCode}: {result.ErrorMessage}");

                    if (deleteIncompleteOnCancel && File.Exists(outputPath))
                    {
                        try { File.Delete(outputPath); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                result.Duration = stopwatch.Elapsed;
                result.Success = false;
                result.ErrorMessage = $"Execution exception: {ex.Message}";
                LogReceived?.Invoke($"[EXCEPTION] {ex.Message}");
            }

            return result;
        }

        private void ParseProgressPipe(string line, CompressionProgress progress, VideoInfo? videoInfo)
        {
            var parts = line.Split('=', 2);
            if (parts.Length != 2) return;

            string key = parts[0].Trim();
            string val = parts[1].Trim();

            bool updated = false;

            switch (key)
            {
                case "frame":
                    if (long.TryParse(val, out long f))
                    {
                        progress.Frame = f;
                        updated = true;
                    }
                    break;

                case "fps":
                    if (double.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out double fps))
                    {
                        progress.Fps = fps;
                        updated = true;
                    }
                    break;

                case "out_time_us":
                case "out_time_ms":
                    if (long.TryParse(val, out long micros))
                    {
                        // Some versions report microseconds, some milliseconds
                        double seconds = (key == "out_time_us") ? micros / 1000000.0 : micros / 1000.0;
                        progress.CurrentTime = TimeSpan.FromSeconds(seconds);

                        if (videoInfo != null && videoInfo.DurationSeconds > 0)
                        {
                            progress.Percentage = Math.Min(99.9, Math.Max(0, (seconds / videoInfo.DurationSeconds) * 100.0));
                        }
                        updated = true;
                    }
                    break;

                case "out_time":
                    if (TimeSpan.TryParse(val, out var timeSpan))
                    {
                        progress.CurrentTime = timeSpan;
                        if (videoInfo != null && videoInfo.DurationSeconds > 0)
                        {
                            progress.Percentage = Math.Min(99.9, Math.Max(0, (timeSpan.TotalSeconds / videoInfo.DurationSeconds) * 100.0));
                        }
                        updated = true;
                    }
                    break;

                case "speed":
                    progress.Speed = val;
                    updated = true;
                    break;

                case "bitrate":
                    progress.Bitrate = val;
                    updated = true;
                    break;

                case "progress":
                    if (val == "end")
                    {
                        progress.Percentage = 100;
                    }
                    updated = true;
                    break;
            }

            if (updated)
            {
                ProgressUpdated?.Invoke(progress);
            }
        }

        private void ParseStderrFallback(string line, CompressionProgress progress, VideoInfo? videoInfo)
        {
            // Regex match for lines like "frame= 1234 fps= 45.2 q=28.0 size= 15360kB time=00:00:45.67 bitrate=2755.2kbits/s speed=1.85x"
            var match = Regex.Match(line, @"frame=\s*(\d+)\s+fps=\s*([\d\.]+).*?time=\s*(\d{2}:\d{2}:\d{2}\.?\d*).*?speed=\s*([\d\.]+)x");
            if (match.Success)
            {
                if (long.TryParse(match.Groups[1].Value, out long frame)) progress.Frame = frame;
                if (double.TryParse(match.Groups[2].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double fps)) progress.Fps = fps;
                if (TimeSpan.TryParse(match.Groups[3].Value, out TimeSpan ts))
                {
                    progress.CurrentTime = ts;
                    if (videoInfo != null && videoInfo.DurationSeconds > 0)
                    {
                        progress.Percentage = Math.Min(99.9, Math.Max(0, (ts.TotalSeconds / videoInfo.DurationSeconds) * 100.0));
                    }
                }
                progress.Speed = match.Groups[4].Value + "x";

                ProgressUpdated?.Invoke(progress);
            }
        }

        private static string ExtractKeyErrorMessage(string fullLog)
        {
            var lines = fullLog.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("Error", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("Conversion failed!", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("Unknown encoder", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("No such filter", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("Invalid argument", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("Permission denied", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("No space left", StringComparison.OrdinalIgnoreCase))
                {
                    return line;
                }
            }
            return string.Empty;
        }
    }
}
