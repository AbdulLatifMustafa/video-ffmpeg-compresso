using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FFmpegVideoCompressor.Data;
using FFmpegVideoCompressor.Helpers;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Services
{
    public class QueueManagerService : IQueueManagerService
    {
        private readonly DatabaseService _db;
        private readonly IFFmpegService _ffmpegService;
        private readonly List<QueueItem> _queue = new();
        private readonly object _lock = new();

        private CancellationTokenSource? _cts;
        private Task? _workerTask;
        private bool _isPaused = false;

        public bool IsRunning => _workerTask != null && !_workerTask.IsCompleted;
        public bool IsPaused => _isPaused;

        public event Action<QueueItem>? ItemStatusChanged;
        public event Action<QueueItem, CompressionProgress>? ItemProgressUpdated;
        public event Action? QueueStarted;
        public event Action? QueueCompleted;
        public event Action<string>? LogMessage;

        public QueueManagerService(DatabaseService db, IFFmpegService ffmpegService)
        {
            _db = db;
            _ffmpegService = ffmpegService;
        }

        public IReadOnlyList<QueueItem> Items
        {
            get
            {
                lock (_lock)
                {
                    return _queue.ToList();
                }
            }
        }

        public void LoadPendingFromDatabase()
        {
            lock (_lock)
            {
                _queue.Clear();
                var dbItems = _db.LoadPendingQueueItems();
                _queue.AddRange(dbItems);
            }
        }

        public void AddItem(string inputPath, CompressionSettings settings, VideoInfo? videoInfo = null)
        {
            var item = new QueueItem
            {
                InputFilePath = inputPath,
                VideoInfo = videoInfo,
                Settings = settings.Clone(),
                Status = QueueStatus.Waiting,
                InputSizeBytes = File.Exists(inputPath) ? new FileInfo(inputPath).Length : 0,
                DurationSeconds = videoInfo?.DurationSeconds ?? 0
            };

            // Derive output path
            if (string.IsNullOrWhiteSpace(item.Settings.OutputFolder))
            {
                item.Settings.OutputFolder = Path.GetDirectoryName(inputPath) ?? AppDomain.CurrentDomain.BaseDirectory;
            }

            if (string.IsNullOrWhiteSpace(item.Settings.OutputFileName))
            {
                string baseName = Path.GetFileNameWithoutExtension(inputPath);
                item.Settings.OutputFileName = $"{baseName}_compressed.{item.Settings.ContainerFormat.ToLowerInvariant()}";
            }

            item.OutputFilePath = item.Settings.GetFullOutputPath();

            // Save to SQLite
            _db.InsertQueueItem(item);

            lock (_lock)
            {
                _queue.Add(item);
            }

            ItemStatusChanged?.Invoke(item);
            LogMessage?.Invoke($"[QUEUE] Added to queue: {Path.GetFileName(inputPath)}");
        }

        public void RemoveItem(long id)
        {
            lock (_lock)
            {
                var item = _queue.FirstOrDefault(x => x.Id == id);
                if (item != null && item.Status != QueueStatus.Processing)
                {
                    _queue.Remove(item);
                    _db.DeleteQueueItem(id);
                    ItemStatusChanged?.Invoke(item);
                }
            }
        }

        public void ClearCompleted()
        {
            lock (_lock)
            {
                var completed = _queue.Where(x => x.Status == QueueStatus.Completed || x.Status == QueueStatus.Cancelled).ToList();
                foreach (var item in completed)
                {
                    _queue.Remove(item);
                    _db.DeleteQueueItem(item.Id);
                }
            }
        }

        public void ClearAll()
        {
            // Stop worker before acquiring _lock to avoid deadlock with listeners reading Items
            if (IsRunning)
            {
                StopQueue();
            }

            lock (_lock)
            {
                _queue.Clear();
                _db.ClearQueue();
            }
        }

        public void RetryFailed()
        {
            lock (_lock)
            {
                foreach (var item in _queue.Where(x => x.Status == QueueStatus.Failed || x.Status == QueueStatus.Cancelled))
                {
                    item.Status = QueueStatus.Waiting;
                    item.ProgressPercentage = 0;
                    item.ErrorMessage = string.Empty;
                    _db.UpdateQueueItem(item);
                    ItemStatusChanged?.Invoke(item);
                }
            }

            if (!IsRunning)
            {
                StartQueue();
            }
        }

        public void StartQueue()
        {
            if (IsRunning)
            {
                if (_isPaused)
                {
                    _isPaused = false;
                    LogMessage?.Invoke("[QUEUE] Resumed batch processing.");
                }
                return;
            }

            _cts = new CancellationTokenSource();
            _isPaused = false;
            QueueStarted?.Invoke();
            LogMessage?.Invoke("[QUEUE] Starting batch queue processor thread...");

            _workerTask = Task.Run(() => ProcessQueueWorkerAsync(_cts.Token));
        }

        public void PauseQueue()
        {
            _isPaused = true;
            LogMessage?.Invoke("[QUEUE] Queue processing paused after current task.");
        }

        public void ResumeQueue()
        {
            _isPaused = false;
            LogMessage?.Invoke("[QUEUE] Queue processing resumed.");
            if (!IsRunning)
            {
                StartQueue();
            }
        }

        public void StopQueue()
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                LogMessage?.Invoke("[QUEUE] Stopping batch queue...");
                _cts.Cancel();
            }
        }

        private async Task ProcessQueueWorkerAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (_isPaused)
                    {
                        await Task.Delay(500, token);
                        continue;
                    }

                    QueueItem? nextItem = null;
                    lock (_lock)
                    {
                        nextItem = _queue.FirstOrDefault(x => x.Status == QueueStatus.Waiting);
                    }

                    if (nextItem == null)
                    {
                        // All finished
                        break;
                    }

                    await ProcessSingleItemAsync(nextItem, token);
                }
            }
            catch (OperationCanceledException)
            {
                LogMessage?.Invoke("[QUEUE] Batch queue cancelled.");
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke($"[QUEUE ERROR] Worker loop error: {ex.Message}");
                LoggerService.Instance.Error("Batch queue worker loop error.", ex);
            }
            finally
            {
                QueueCompleted?.Invoke();
                LogMessage?.Invoke("[QUEUE] Batch processing finished.");
            }
        }

        private async Task ProcessSingleItemAsync(QueueItem item, CancellationToken token)
        {
            item.Status = QueueStatus.Processing;
            item.ProgressPercentage = 0;
            _db.UpdateQueueItem(item);
            ItemStatusChanged?.Invoke(item);

            try
            {
                // Ensure VideoInfo is loaded if not already
                if (item.VideoInfo == null && !string.IsNullOrWhiteSpace(_ffmpegService.FFprobePath))
                {
                    var ffprobe = new FFprobeService(_ffmpegService.FFprobePath);
                    item.VideoInfo = await ffprobe.GetVideoInfoAsync(item.InputFilePath, token);
                    if (item.VideoInfo != null)
                    {
                        item.DurationSeconds = item.VideoInfo.DurationSeconds;
                        item.InputSizeBytes = item.VideoInfo.FileSizeBytes;
                    }
                }

                var compressor = new CompressionService(_ffmpegService.FFmpegPath);

                compressor.ProgressUpdated += (prog) =>
                {
                    item.ProgressPercentage = prog.Percentage;
                    item.Speed = prog.Speed;
                    item.CurrentFps = prog.Fps;
                    item.CurrentTimeStr = prog.FormattedCurrentTime;
                    ItemProgressUpdated?.Invoke(item, prog);
                };

                compressor.LogReceived += (log) =>
                {
                    LogMessage?.Invoke(log);
                };

                var result = await compressor.CompressAsync(
                    item.InputFilePath, 
                    item.OutputFilePath, 
                    item.Settings, 
                    item.VideoInfo, 
                    deleteIncompleteOnCancel: true, 
                    cancellationToken: token);

                if (result.Success)
                {
                    item.Status = QueueStatus.Completed;
                    item.ProgressPercentage = 100;
                    item.OutputSizeBytes = result.OutputSizeBytes;
                    item.ElapsedSeconds = result.Duration.TotalSeconds;
                    item.CompletedAt = DateTime.UtcNow;
                    _db.UpdateQueueItem(item);

                    // Add history record in SQLite
                    string summary = $"{item.Settings.VideoCodec}, CRF {item.Settings.Crf}, {item.Settings.Preset}, {item.Settings.AudioCodec}";
                    _db.AddHistory(result, summary);
                }
                else if (result.Cancelled)
                {
                    item.Status = QueueStatus.Cancelled;
                    item.ErrorMessage = "Cancelled";
                    _db.UpdateQueueItem(item);
                }
                else
                {
                    item.Status = QueueStatus.Failed;
                    item.ErrorMessage = result.ErrorMessage;
                    _db.UpdateQueueItem(item);
                }
            }
            catch (Exception ex)
            {
                item.Status = QueueStatus.Failed;
                item.ErrorMessage = ex.Message;
                _db.UpdateQueueItem(item);
                LoggerService.Instance.Error($"Queue item failed for '{item.InputFilePath}'.", ex);
            }

            ItemStatusChanged?.Invoke(item);
        }
    }
}
