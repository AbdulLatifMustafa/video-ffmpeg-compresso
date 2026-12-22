using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FFmpegVideoCompressor.Helpers;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Services
{
    public class FFmpegService : IFFmpegService
    {
        private static readonly Regex VersionRegex = new(@"ffmpeg version\s+([^\s]+)", RegexOptions.Compiled);

        private readonly List<string> _missingDependencies = new();

        public string FFmpegPath { get; private set; } = string.Empty;
        public string FFprobePath { get; private set; } = string.Empty;
        public FFmpegCapabilities Capabilities { get; private set; } = new();
        public IReadOnlyList<string> MissingDependencies => _missingDependencies;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(FFmpegPath) && File.Exists(FFmpegPath) && Capabilities.IsAvailable;

        public async Task<bool> InitializeAsync(string? customFFmpegPath = null, string? customFFprobePath = null)
        {
            _missingDependencies.Clear();

            FFmpegPath = ResolveExecutable("ffmpeg.exe", customFFmpegPath);
            FFprobePath = ResolveExecutable("ffprobe.exe", customFFprobePath);

            if (string.IsNullOrWhiteSpace(FFmpegPath))
            {
                _missingDependencies.Add("ffmpeg.exe");
                if (string.IsNullOrWhiteSpace(FFprobePath))
                    _missingDependencies.Add("ffprobe.exe");

                Capabilities = new FFmpegCapabilities { IsAvailable = false, FFmpegVersion = "Not found" };
                LoggerService.Instance.Warning("FFmpeg executable (ffmpeg.exe) was not found in any search path.");
                return false;
            }

            // Pre-flight PE import check prevents native Windows "System Error - DLL was not found" popups
            var depCheck = PeDependencyChecker.CheckExecutable(FFmpegPath);
            if (!depCheck.IsComplete)
            {
                _missingDependencies.AddRange(depCheck.MissingLibraries);
                Capabilities = new FFmpegCapabilities
                {
                    FFmpegPath = FFmpegPath,
                    FFprobePath = FFprobePath,
                    IsAvailable = false,
                    FFmpegVersion = "Missing DLLs"
                };

                LoggerService.Instance.Error(
                    $"Missing DLL dependencies for '{FFmpegPath}': {string.Join(", ", depCheck.MissingLibraries)}");
                return false;
            }

            if (!string.IsNullOrWhiteSpace(FFprobePath))
            {
                var probeDepCheck = PeDependencyChecker.CheckExecutable(FFprobePath);
                if (!probeDepCheck.IsComplete)
                {
                    foreach (var dll in probeDepCheck.MissingLibraries)
                    {
                        if (!_missingDependencies.Contains(dll, StringComparer.OrdinalIgnoreCase))
                            _missingDependencies.Add(dll);
                    }
                    LoggerService.Instance.Warning(
                        $"Missing DLL dependencies for '{FFprobePath}': {string.Join(", ", probeDepCheck.MissingLibraries)}");
                }
            }

            Capabilities = await DiscoverCapabilitiesAsync(FFmpegPath, FFprobePath);
            if (!Capabilities.IsAvailable)
            {
                LoggerService.Instance.Error(
                    $"FFmpeg executable at '{FFmpegPath}' failed to run. Replace with a complete static FFmpeg build.");
            }
            return Capabilities.IsAvailable;
        }

        public string ResolveExecutable(string exeName, string? preferredPath = null)
        {
            // 1. Explicit path given
            if (!string.IsNullOrWhiteSpace(preferredPath) && File.Exists(preferredPath))
            {
                return Path.GetFullPath(preferredPath);
            }

            string appDir = AppDomain.CurrentDomain.BaseDirectory;

            // 2. ApplicationDirectory/FFmpeg/ffmpeg.exe
            string localSubDir = Path.Combine(appDir, "FFmpeg", exeName);
            if (File.Exists(localSubDir)) return Path.GetFullPath(localSubDir);

            // 3. ApplicationDirectory/ffmpeg.exe
            string localDir = Path.Combine(appDir, exeName);
            if (File.Exists(localDir)) return Path.GetFullPath(localDir);

            // 4. Check PATH environment variable
            string? pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrWhiteSpace(pathEnv))
            {
                foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                {
                    try
                    {
                        string candidate = Path.Combine(dir.Trim(), exeName);
                        if (File.Exists(candidate))
                        {
                            return Path.GetFullPath(candidate);
                        }
                    }
                    catch { }
                }
            }

            // 5. Common installation folders on Windows
            string[] commonPaths = new[]
            {
                @"C:\msys64\mingw64\bin",
                @"C:\ffmpeg\bin",
                @"C:\ffmpeg",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FFmpeg", "bin"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FFmpeg"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FFmpeg", "bin")
            };

            foreach (var common in commonPaths)
            {
                string candidate = Path.Combine(common, exeName);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }

            return string.Empty;
        }

        private async Task<FFmpegCapabilities> DiscoverCapabilitiesAsync(string ffmpegPath, string ffprobePath)
        {
            var caps = new FFmpegCapabilities
            {
                FFmpegPath = ffmpegPath,
                FFprobePath = ffprobePath,
                IsAvailable = true
            };

            // First verify ffmpeg.exe launches cleanly before launching parallel capability scans
            uint prevErrorMode = PeDependencyChecker.SuppressOsErrorDialogs();
            ProcessResult verResult;
            try
            {
                verResult = await ProcessHelper.ExecuteAsync(ffmpegPath, "-version", 5000);
            }
            finally
            {
                PeDependencyChecker.RestoreOsErrorDialogs(prevErrorMode);
            }

            if (!verResult.Success || string.IsNullOrWhiteSpace(verResult.StandardOutput))
            {
                caps.IsAvailable = false;
                caps.FFmpegVersion = "Error / Missing DLLs";
                LoggerService.Instance.Error($"ffmpeg -version failed with exit code {verResult.ExitCode}: {verResult.StandardError.Trim()}");
                return caps;
            }

            var match = VersionRegex.Match(verResult.StandardOutput);
            caps.FFmpegVersion = match.Success ? match.Groups[1].Value : "Detected";
            LoggerService.Instance.Info($"FFmpeg detected: {ffmpegPath} (version {caps.FFmpegVersion})");

            // Query encoders, hardware accelerators, and formats concurrently for faster startup
            var encTask = ProcessHelper.ExecuteAsync(ffmpegPath, "-encoders", 10000);
            var hwTask = ProcessHelper.ExecuteAsync(ffmpegPath, "-hwaccels", 10000);
            var fmtTask = ProcessHelper.ExecuteAsync(ffmpegPath, "-formats", 10000);

            await Task.WhenAll(encTask, hwTask, fmtTask);

            var encResult = encTask.Result;
            if (encResult.Success && !string.IsNullOrWhiteSpace(encResult.StandardOutput))
            {
                ParseEncoders(encResult.StandardOutput, caps);
            }

            var hwResult = hwTask.Result;
            if (hwResult.Success && !string.IsNullOrWhiteSpace(hwResult.StandardOutput))
            {
                ParseHwAccels(hwResult.StandardOutput, caps);
            }

            var fmtResult = fmtTask.Result;
            if (fmtResult.Success && !string.IsNullOrWhiteSpace(fmtResult.StandardOutput))
            {
                ParseFormats(fmtResult.StandardOutput, caps);
            }

            return caps;
        }

        private void ParseEncoders(string output, FFmpegCapabilities caps)
        {
            // Typical line: " V..... libx264              libx264 H.264 / AVC / MPEG-4 AVC / ..."
            // " A..... aac                  AAC (Advanced Audio Coding) ..."
            var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            bool tableStarted = false;

            foreach (var line in lines)
            {
                if (line.Trim().StartsWith("------"))
                {
                    tableStarted = true;
                    continue;
                }

                if (!tableStarted || line.Length < 9) continue;

                char type = line[1]; // 'V' for video, 'A' for audio, 'S' for subtitle
                string rest = line.Substring(8).Trim();
                var parts = rest.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 0)
                {
                    string encoderName = parts[0];
                    if (type == 'V')
                        caps.VideoEncoders.Add(encoderName);
                    else if (type == 'A')
                        caps.AudioEncoders.Add(encoderName);
                }
            }
        }

        private void ParseHwAccels(string output, FFmpegCapabilities caps)
        {
            var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("Hardware") || line.StartsWith("---"))
                    continue;

                caps.HardwareAccelerators.Add(line);
            }
        }

        private void ParseFormats(string output, FFmpegCapabilities caps)
        {
            var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            bool tableStarted = false;

            foreach (var line in lines)
            {
                if (line.Trim().StartsWith("--"))
                {
                    tableStarted = true;
                    continue;
                }

                if (!tableStarted || line.Length < 5) continue;

                string rest = line.Substring(4).Trim();
                var parts = rest.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 0)
                {
                    string formatName = parts[0];
                    caps.Formats.Add(formatName);
                }
            }
        }
    }
}
