using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Navigation;
using FFmpegVideoCompressor.Services;

namespace FFmpegVideoCompressor.Views
{
    public partial class MissingFilesDialog : Window
    {
        private const string UrlGyan = "https://www.gyan.dev/ffmpeg/builds/";
        private const string UrlBtbn = "https://github.com/BtbN/FFmpeg-Builds/releases";
        private const string UrlOfficial = "https://ffmpeg.org/download.html";
        private const string UrlMsys2 = "https://www.msys2.org/";

        private readonly string _executablePath;
        private readonly IReadOnlyList<string> _missingFiles;
        private readonly bool _hasMinGwDllMissing;

        public bool OpenSettingsRequested { get; private set; }

        public MissingFilesDialog(string executablePath, IReadOnlyList<string> missingFiles)
        {
            InitializeComponent();
            ThemeService.Instance.ApplyWindowChrome(this);

            _executablePath = executablePath;
            _missingFiles = missingFiles;

            txtTargetPath.Text = string.IsNullOrWhiteSpace(executablePath) ? "(not found)" : executablePath;
            txtMissingList.Text = missingFiles.Count > 0
                ? string.Join(Environment.NewLine, missingFiles)
                : "(unknown missing runtime library)";

            // Show MSYS2 link only when a MinGW runtime DLL (e.g., libgcc_s_seh-1.dll / zlib1.dll) is missing
            _hasMinGwDllMissing = missingFiles.Any(f =>
                f.StartsWith("libgcc", StringComparison.OrdinalIgnoreCase) ||
                f.StartsWith("libstdc++", StringComparison.OrdinalIgnoreCase) ||
                f.StartsWith("libwinpthread", StringComparison.OrdinalIgnoreCase) ||
                f.Equals("zlib1.dll", StringComparison.OrdinalIgnoreCase));

            lnkMsys2Container.Visibility = _hasMinGwDllMissing ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnLinkNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                LoggerService.Instance.Error($"Failed to open URL: {e.Uri.AbsoluteUri}", ex);
            }
            e.Handled = true;
        }

        private void btnCopyDetails_Click(object sender, RoutedEventArgs e)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Video Compressor - Missing Engine Files Report");
            sb.AppendLine($"Executable: {_executablePath}");
            sb.AppendLine("Missing Files:");
            foreach (string file in _missingFiles)
            {
                sb.AppendLine($"  - {file}");
            }
            sb.AppendLine();
            sb.AppendLine("Official Download Sources:");
            sb.AppendLine($"  - Windows Static Build (Gyan.dev): {UrlGyan}");
            sb.AppendLine($"  - Windows Builds (BtbN GitHub): {UrlBtbn}");
            sb.AppendLine($"  - FFmpeg Official: {UrlOfficial}");
            if (_hasMinGwDllMissing)
            {
                sb.AppendLine($"  - MSYS2 (MinGW runtime DLLs): {UrlMsys2}");
            }
            sb.AppendLine($"Logs Directory: {LoggerService.Instance.LogsDirectory}");

            Clipboard.SetText(sb.ToString());
            MessageBox.Show(
                this,
                LocalizationService.Instance.Get("DlgCopiedMsg"),
                LocalizationService.Instance.Get("DlgCopiedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void btnOpenLogs_Click(object sender, RoutedEventArgs e)
        {
            string logsDir = LoggerService.Instance.LogsDirectory;
            Directory.CreateDirectory(logsDir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{logsDir}\"") { UseShellExecute = true });
        }

        private void btnOpenSettings_Click(object sender, RoutedEventArgs e)
        {
            OpenSettingsRequested = true;
            DialogResult = true;
            Close();
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            OpenSettingsRequested = false;
            DialogResult = false;
            Close();
        }
    }
}
