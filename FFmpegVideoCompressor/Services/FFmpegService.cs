using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FFmpegVideoCompressor.Helpers;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Services
{
    public class FFmpegService
    {
        public string FFmpegPath { get; private set; } = string.Empty;
        public string FFprobePath { get; private set; } = string.Empty;
        public FFmpegCapabilities Capabilities { get; private set; } = new();

        public bool IsConfigured => !string.IsNullOrWhiteSpace(FFmpegPath) && File.Exists(FFmpegPath);

        public async Task<bool> InitializeAsync(string? customFFmpegPath = null, string? customFFprobePath = null)
        {
            FFmpegPath = ResolveExecutable("ffmpeg.exe", customFFmpegPath);
            FFprobePath = ResolveExecutable("ffprobe.exe", customFFprobePath);

            if (string.IsNullOrWhiteSpace(FFmpegPath))
            {
                Capabilities = new FFmpegCapabilities { IsAvailable = false };
                return false;
            }

            Capabilities = await DiscoverCapabilitiesAsync(FFmpegPath, FFprobePath);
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

            // Version check
            var verResult = await ProcessHelper.ExecuteAsync(ffmpegPath, "-version", 5000);
            if (verResult.Success && !string.IsNullOrWhiteSpace(verResult.StandardOutput))
            {
                var match = Regex.Match(verResult.StandardOutput, @"ffmpeg version\s+([^\s]+)");
                caps.FFmpegVersion = match.Success ? match.Groups[1].Value : "Detected";
            }

            // Query Encoders (ffmpeg -encoders)
            var encResult = await ProcessHelper.ExecuteAsync(ffmpegPath, "-encoders", 10000);
            if (encResult.Success && !string.IsNullOrWhiteSpace(encResult.StandardOutput))
            {
                ParseEncoders(encResult.StandardOutput, caps);
            }

            // Query Hardware Accelerators (ffmpeg -hwaccels)
            var hwResult = await ProcessHelper.ExecuteAsync(ffmpegPath, "-hwaccels", 10000);
            if (hwResult.Success && !string.IsNullOrWhiteSpace(hwResult.StandardOutput))
            {
                ParseHwAccels(hwResult.StandardOutput, caps);
            }

            // Query Formats (ffmpeg -formats)
            var fmtResult = await ProcessHelper.ExecuteAsync(ffmpegPath, "-formats", 10000);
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
