using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Services
{
    public interface IFFmpegService
    {
        string FFmpegPath { get; }
        string FFprobePath { get; }
        FFmpegCapabilities Capabilities { get; }
        IReadOnlyList<string> MissingDependencies { get; }
        bool IsConfigured { get; }
        Task<bool> InitializeAsync(string? customFFmpegPath = null, string? customFFprobePath = null);
        string ResolveExecutable(string exeName, string? preferredPath = null);
    }

    public interface ISettingsService
    {
        AppSettings CurrentSettings { get; }
        event Action<AppSettings>? SettingsSaved;
        void SaveSettings(AppSettings settings);
        void Reload();
    }

    public interface IThemeService
    {
        AppThemeMode CurrentMode { get; }
        bool IsDarkActive { get; }
        event Action? ThemeChanged;
        void Initialize(string? savedThemeMode);
        void ApplyTheme(AppThemeMode mode);
        void ApplyWindowChrome(Window window);
        void Shutdown();
    }

    public interface ILocalizationService
    {
        AppLanguage CurrentLanguage { get; }
        bool IsArabic { get; }
        string FlowDirectionString { get; }
        string WindowTitle { get; }
        event Action? LanguageChanged;
        string Get(string key, string fallback = "");
        void SetLanguage(AppLanguage language);
    }

    public interface ILoggerService
    {
        string LogsDirectory { get; }
        void Info(string message);
        void Warning(string message);
        void Error(string message, Exception? exception = null);
        void Flush();
    }

    public interface IQueueManagerService
    {
        bool IsRunning { get; }
        bool IsPaused { get; }
        IReadOnlyList<QueueItem> Items { get; }
        event Action<QueueItem>? ItemStatusChanged;
        event Action<QueueItem, CompressionProgress>? ItemProgressUpdated;
        event Action? QueueStarted;
        event Action? QueueCompleted;
        event Action<string>? LogMessage;
        void LoadPendingFromDatabase();
        void AddItem(string inputPath, CompressionSettings settings, VideoInfo? videoInfo = null);
        void RemoveItem(long id);
        void ClearCompleted();
        void ClearAll();
        void RetryFailed();
        void StartQueue();
        void PauseQueue();
        void ResumeQueue();
        void StopQueue();
    }
}
