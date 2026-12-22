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
            var outLock = new object();
            var errLock = new object();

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

            var outputDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var errorDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null)
                {
                    outputDone.TrySetResult(true);
                }
                else
                {
                    lock (outLock) stdout.AppendLine(e.Data);
                }
            };

            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data == null)
                {
                    errorDone.TrySetResult(true);
                }
                else
                {
                    lock (errLock) stderr.AppendLine(e.Data);
                }
            };

            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                var cancelTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using var reg = cancellationToken.Register(() =>
                {
                    SafeKillProcess(process);
                    cancelTcs.TrySetCanceled();
                });

                var waitForExitTask = Task.Run(() => process.WaitForExit(timeoutMs));
                var completedTask = await Task.WhenAny(waitForExitTask, cancelTcs.Task);

                if (completedTask == waitForExitTask && await waitForExitTask)
                {
                    // Await remaining pipe drains asynchronously without blocking thread-pool threads
                    await Task.WhenAny(Task.WhenAll(outputDone.Task, errorDone.Task), Task.Delay(2000));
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

            lock (outLock) result.StandardOutput = stdout.ToString();
            lock (errLock) result.StandardError = string.IsNullOrWhiteSpace(result.StandardError) ? stderr.ToString() : result.StandardError;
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
