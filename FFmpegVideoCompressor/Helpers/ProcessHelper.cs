using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FFmpegVideoCompressor.Helpers
{
    public class ProcessResult
    {
        public int ExitCode { get; set; }
        public string StandardOutput { get; set; } = string.Empty;
        public string StandardError { get; set; } = string.Empty;
        public bool Success => ExitCode == 0;
    }

    public static class ProcessHelper
    {
        public static async Task<ProcessResult> ExecuteAsync(
            string executablePath, 
            string arguments, 
            int timeoutMs = 30000, 
            CancellationToken cancellationToken = default)
        {
            var result = new ProcessResult();
            var stdout = new StringBuilder();
            var stderr = new StringBuilder();

            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using var outputWaitHandle = new AutoResetEvent(false);
            using var errorWaitHandle = new AutoResetEvent(false);

            process.OutputDataReceived += (s, e) =>
            {
                if (e.Data == null)
                    outputWaitHandle.Set();
                else
                    stdout.AppendLine(e.Data);
            };

            process.ErrorDataReceived += (s, e) =>
            {
                if (e.Data == null)
                    errorWaitHandle.Set();
                else
                    stderr.AppendLine(e.Data);
            };

            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                var tcs = new TaskCompletionSource<bool>();
                using var reg = cancellationToken.Register(() =>
                {
                    try { SafeKillProcess(process); } catch { }
                    tcs.TrySetCanceled();
                });

                var waitForExitTask = Task.Run(() => process.WaitForExit(timeoutMs));
                var completedTask = await Task.WhenAny(waitForExitTask, tcs.Task);

                if (completedTask == waitForExitTask && await waitForExitTask)
                {
                    outputWaitHandle.WaitOne(2000);
                    errorWaitHandle.WaitOne(2000);
                    result.ExitCode = process.ExitCode;
                }
                else
                {
                    SafeKillProcess(process);
                    result.ExitCode = -1;
                    result.StandardError = "Process execution timed out or was cancelled.";
                }
            }
            catch (Exception ex)
            {
                result.ExitCode = -2;
                result.StandardError = $"Process execution error: {ex.Message}";
            }

            result.StandardOutput = stdout.ToString();
            result.StandardError = string.IsNullOrWhiteSpace(result.StandardError) ? stderr.ToString() : result.StandardError;
            return result;
        }

        public static void SafeKillProcess(Process? process)
        {
            if (process == null) return;
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch { }
        }
    }
}
