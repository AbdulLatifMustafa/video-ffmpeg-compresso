using System;
using System.Collections.Generic;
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
        private const int MaxErrorLogLines = 200;
        private const long ProgressThrottleMs = 120;

        private static readonly Regex StderrProgressRegex = new(
            @"frame=\s*(\d+)\s+fps=\s*([\d\.]+).*?time=\s*(\d{2}:\d{2}:\d{2}\.?\d*).*?speed=\s*([\d\.]+)x",
            RegexOptions.Compiled);

        private readonly string _ffmpegPath;
        private long _lastEmitTick;
        private bool _hasOutTimeUs;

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
            _lastEmitTick = 0;
            _hasOutTimeUs = false;

            var result = new CompressionResult
            {
                InputFilePath = inputPath,
                OutputFilePath = outputPath
            };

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

                if (!string.IsNullOrWhiteSpace(outDir))
                {
                    var drive = new DriveInfo(Path.GetPathRoot(outDir) ?? "C:\\");
                    if (drive.IsReady && drive.AvailableFreeSpace < 50L * 1024 * 1024)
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

            string arguments = CommandBuilder.BuildArguments(inputPath, outputPath, settings, includeProgress: true);

            LogReceived?.Invoke($"[INFO] Starting compression: {Path.GetFileName(inputPath)}");
            LogReceived?.Invoke($"[CMD] ffmpeg {arguments}");

            var progress = new CompressionProgress
            {
                TotalTime = videoInfo?.Duration ?? TimeSpan.Zero
            };

            // Fixed-capacity rolling ring of recent stderr lines to avoid unbounded memory usage on long encodes
            var errorLines = new Queue<string>(MaxErrorLogLines);
            var errorLock = new object();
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

            process.ErrorDataReceived += (_, e) =>
            {
                if (string.IsNullOrWhiteSpace(e.Data)) return;

                lock (errorLock)
                {
                    if (errorLines.Count >= MaxErrorLogLines)
                        errorLines.Dequeue();
                    errorLines.Enqueue(e.Data);
                }

                LogReceived?.Invoke(e.Data);
                ParseStderrFallback(e.Data, progress, videoInfo);
            };

            process.OutputDataReceived += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                {
                    ParseProgressPipe(e.Data, progress, videoInfo);
                }
            };

            try
            {
                process.Start();

                // Lower CPU priority slightly so Windows and foreground apps stay responsive during encoding
                try
                {
                    process.PriorityClass = ProcessPriorityClass.BelowNormal;
                }
                catch { }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using var reg = cancellationToken.Register(() =>
                {
                    isCancelled = true;
                    LogReceived?.Invoke("[WARN] Cancellation requested. Terminating FFmpeg process...");
                    ProcessHelper.SafeKillProcess(process);
                    tcs.TrySetCanceled();
                });

                var processWaitTask = Task.Run(() => process.WaitForExit());
                await Task.WhenAny(processWaitTask, tcs.Task);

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

                    progress.Percentage = 100;
                    progress.CurrentTime = progress.TotalTime;
                    ProgressUpdated?.Invoke(progress);

                    LogReceived?.Invoke($"[SUCCESS] Compression finished in {stopwatch.Elapsed:mm\\:ss}.");
                    LogReceived?.Invoke($"[STATS] Input: {FileSizeHelper.FormatBytes(result.InputSizeBytes)} | Output: {FileSizeHelper.FormatBytes(result.OutputSizeBytes)} | Saved: {FileSizeHelper.FormatBytes(result.SavedBytes)} ({result.ReductionPercentage:0.0}%)");
                }
                else
                {
                    result.Success = false;
                    string errSummary;
                    lock (errorLock)
                    {
                        errSummary = ExtractKeyErrorMessage(errorLines);
                    }
                    result.ErrorMessage = string.IsNullOrWhiteSpace(errSummary)
                        ? $"FFmpeg exited with error code {process.ExitCode}."
                        : errSummary;

                    LogReceived?.Invoke($"[ERROR] FFmpeg failed with exit code {process.ExitCode}: {result.ErrorMessage}");
                    LoggerService.Instance.Error($"Compression failed for '{inputPath}' (exit {process.ExitCode}): {result.ErrorMessage}");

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
                LoggerService.Instance.Error($"Compression exception for '{inputPath}'.", ex);
            }

            return result;
        }

        private void ParseProgressPipe(string line, CompressionProgress progress, VideoInfo? videoInfo)
        {
            int eqIdx = line.IndexOf('=');
            if (eqIdx <= 0) return;

            string key = line.Substring(0, eqIdx).Trim();
            string val = line.Substring(eqIdx + 1).Trim();

            switch (key)
            {
                case "frame":
                    if (long.TryParse(val, out long f))
                        progress.Frame = f;
                    break;

                case "fps":
                    if (double.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out double fps))
                        progress.Fps = fps;
                    break;

                case "out_time_us":
                    if (long.TryParse(val, out long micros) && micros >= 0)
                    {
                        _hasOutTimeUs = true;
                        UpdateTimeProgress(progress, TimeSpan.FromSeconds(micros / 1_000_000.0), videoInfo);
                    }
                    break;

                case "out_time_ms":
                    if (!_hasOutTimeUs && long.TryParse(val, out long msField) && msField >= 0)
                    {
                        // FFmpeg writes microseconds into out_time_ms in many builds
                        UpdateTimeProgress(progress, TimeSpan.FromSeconds(msField / 1_000_000.0), videoInfo);
                    }
                    break;

                case "out_time":
                    if (!_hasOutTimeUs && TimeSpan.TryParse(val, out var timeSpan))
                    {
                        UpdateTimeProgress(progress, timeSpan, videoInfo);
                    }
                    break;

                case "speed":
                    progress.Speed = val;
                    break;

                case "bitrate":
                    progress.Bitrate = val;
                    break;

                case "progress":
                    // Emit once per progress block (instead of 8x per block) and throttle to avoid UI load
                    bool isEnd = val == "end";
                    if (isEnd)
                    {
                        progress.Percentage = 100;
                        ProgressUpdated?.Invoke(progress);
                        _lastEmitTick = Environment.TickCount64;
                    }
                    else
                    {
                        EmitThrottled(progress);
                    }
                    break;
            }
        }

        private static void UpdateTimeProgress(CompressionProgress progress, TimeSpan current, VideoInfo? videoInfo)
        {
            progress.CurrentTime = current;
            if (videoInfo != null && videoInfo.DurationSeconds > 0)
            {
                progress.Percentage = Math.Min(99.9, Math.Max(0, (current.TotalSeconds / videoInfo.DurationSeconds) * 100.0));
            }
        }

        private void ParseStderrFallback(string line, CompressionProgress progress, VideoInfo? videoInfo)
        {
            if (_hasOutTimeUs) return;

            var match = StderrProgressRegex.Match(line);
            if (!match.Success) return;

            if (long.TryParse(match.Groups[1].Value, out long frame)) progress.Frame = frame;
            if (double.TryParse(match.Groups[2].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double fps)) progress.Fps = fps;
            if (TimeSpan.TryParse(match.Groups[3].Value, out TimeSpan ts))
            {
                UpdateTimeProgress(progress, ts, videoInfo);
            }
            progress.Speed = match.Groups[4].Value + "x";

            EmitThrottled(progress);
        }

        private void EmitThrottled(CompressionProgress progress)
        {
            long now = Environment.TickCount64;
            if (now - _lastEmitTick >= ProgressThrottleMs)
            {
                _lastEmitTick = now;
                ProgressUpdated?.Invoke(progress);
            }
        }

        private static string ExtractKeyErrorMessage(Queue<string> lines)
        {
            if (lines.Count == 0) return string.Empty;

            var arr = lines.ToArray();
            for (int i = arr.Length - 1; i >= 0; i--)
            {
                string line = arr[i].Trim();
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
