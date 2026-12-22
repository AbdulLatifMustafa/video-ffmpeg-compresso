using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FFmpegVideoCompressor.Data;
using FFmpegVideoCompressor.Services;

namespace FFmpegVideoCompressor
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Wire global exception logging into Logs/ folder
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            LoggerService.Instance.Info("Application started.");

            // Initialize saved theme (defaults to System / Windows theme) before showing main window
            var settings = DatabaseService.Instance.LoadAppSettings();
            ThemeService.Instance.Initialize(settings.Theme);
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            LoggerService.Instance.Error("Unhandled UI exception.", e.Exception);
            LoggerService.Instance.Flush();
        }

        private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
                LoggerService.Instance.Error("Unhandled domain exception.", ex);
            else
                LoggerService.Instance.Error($"Unhandled domain error: {e.ExceptionObject}");

            LoggerService.Instance.Flush();
        }

        private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            LoggerService.Instance.Error("Unobserved background task exception.", e.Exception);
            e.SetObserved();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            LoggerService.Instance.Info("Application exited cleanly.");
            ThemeService.Instance.Shutdown();
            LoggerService.Instance.Dispose();
            base.OnExit(e);
        }
    }
}
