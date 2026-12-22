using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FFmpegVideoCompressor.Services
{
    public enum LogLevel
    {
        Info,
        Warning,
        Error
    }

    /// <summary>
    /// Thread-safe, buffered file logger writing daily rotating logs inside a Logs folder.
    /// Keeps app-YYYY-MM-DD.log for general activity and errors-YYYY-MM-DD.log for warnings/errors/exceptions.
    /// </summary>
    public sealed class LoggerService : ILoggerService, IDisposable
    {
        private static LoggerService? _instance;
        private static readonly object _initLock = new();

        public static LoggerService Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_initLock)
                    {
                        _instance ??= new LoggerService();
                    }
                }
                return _instance;
            }
        }

        public string LogsDirectory { get; }

        private readonly ConcurrentQueue<(LogLevel Level, string Entry)> _queue = new();
        private readonly AutoResetEvent _signal = new(false);
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _writerTask;
        private bool _disposed;

        private LoggerService()
        {
            LogsDirectory = ResolveLogsDirectory();
            _writerTask = Task.Run(FlushLoopAsync);
        }

        private static string ResolveLogsDirectory()
        {
            string primary = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
            try
            {
                Directory.CreateDirectory(primary);
                string probe = Path.Combine(primary, ".write_test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return primary;
            }
            catch
            {
                string fallback = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "FFmpegVideoCompressor",
                    "Logs");
                Directory.CreateDirectory(fallback);
                return fallback;
            }
        }

        public void Info(string message) => Enqueue(LogLevel.Info, message);
        public void Warning(string message) => Enqueue(LogLevel.Warning, message);

        public void Error(string message, Exception? exception = null)
        {
            if (exception != null)
            {
                Enqueue(LogLevel.Error, $"{message}{Environment.NewLine}{exception}");
            }
            else
            {
                Enqueue(LogLevel.Error, message);
            }
        }

        public void Flush()
        {
            WritePendingBatch();
        }

        private void Enqueue(LogLevel level, string message)
        {
            if (_disposed) return;

            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string tag = level switch
            {
                LogLevel.Warning => "WARN",
                LogLevel.Error => "ERROR",
                _ => "INFO"
            };

            _queue.Enqueue((level, $"[{timestamp}] [{tag}] {message}{Environment.NewLine}"));
            _signal.Set();
        }

        private async Task FlushLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                _signal.WaitOne(500);
                WritePendingBatch();
                if (_cts.IsCancellationRequested) break;
                await Task.Delay(50);
            }

            WritePendingBatch();
        }

        private void WritePendingBatch()
        {
            if (_queue.IsEmpty) return;

            var appBuilder = new StringBuilder();
            var errBuilder = new StringBuilder();

            while (_queue.TryDequeue(out var item))
            {
                appBuilder.Append(item.Entry);
                if (item.Level == LogLevel.Warning || item.Level == LogLevel.Error)
                {
                    errBuilder.Append(item.Entry);
                }
            }

            string dateStamp = DateTime.Now.ToString("yyyy-MM-dd");

            try
            {
                Directory.CreateDirectory(LogsDirectory);

                if (appBuilder.Length > 0)
                {
                    File.AppendAllText(Path.Combine(LogsDirectory, $"app-{dateStamp}.log"), appBuilder.ToString(), Encoding.UTF8);
                }

                if (errBuilder.Length > 0)
                {
                    File.AppendAllText(Path.Combine(LogsDirectory, $"errors-{dateStamp}.log"), errBuilder.ToString(), Encoding.UTF8);
                }
            }
            catch
            {
                // Never crash the app due to logging IO errors
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _cts.Cancel();
            _signal.Set();
            try { _writerTask.Wait(1000); } catch { }
            WritePendingBatch();

            _signal.Dispose();
            _cts.Dispose();
        }
    }
}
