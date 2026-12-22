using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using FFmpegVideoCompressor.Data;
using FFmpegVideoCompressor.Models;
using FFmpegVideoCompressor.Services;

namespace FFmpegVideoCompressor.Views
{
    public partial class SettingsWindow : Window
    {
        private readonly ISettingsService _settingsService;
        private readonly IFFmpegService _ffmpegService;
        private readonly DatabaseService _dbService;
        private readonly ILocalizationService _locService;
        private readonly IThemeService _themeService;

        private readonly AppThemeMode _initialTheme;
        private readonly AppLanguage _initialLanguage;
        private bool _suppressLiveChanges = false;

        public SettingsWindow(ISettingsService settingsService, IFFmpegService ffmpegService, DatabaseService dbService)
        {
            InitializeComponent();
            _settingsService = settingsService;
            _ffmpegService = ffmpegService;
            _dbService = dbService;
            _locService = LocalizationService.Instance;
            _themeService = ThemeService.Instance;

            _initialTheme = _themeService.CurrentMode;
            _initialLanguage = _locService.CurrentLanguage;

            _themeService.ApplyWindowChrome(this);

            PopulateDropdowns();
            LoadSettings();
        }

        private void PopulateDropdowns()
        {
            _suppressLiveChanges = true;

            PopulateThemeDropdown();
            cmbLanguage.ItemsSource = new[]
            {
                new ComboOption("Arabic", "العربية"),
                new ComboOption("English", "English")
            };

            cmbVideoCodec.ItemsSource = new[] { "libx264", "libx265", "libvpx-vp9", "libaom-av1", "mpeg4" };
            cmbHwAccel.ItemsSource = new[] { "CPU", "NVIDIA NVENC", "Intel QSV", "AMD AMF", "Auto" };
            cmbPreset.ItemsSource = new[] { "ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow", "placebo" };
            cmbAudioCodec.ItemsSource = new[] { "AAC", "MP3", "Opus", "Vorbis", "Copy", "Disable Audio" };
            cmbAudioBitrate.ItemsSource = new[] { "64k", "96k", "128k", "160k", "192k", "256k", "320k" };
            cmbContainer.ItemsSource = new[] { "MP4", "MKV", "WebM", "MOV", "AVI" };

            _suppressLiveChanges = false;
        }

        private void PopulateThemeDropdown()
        {
            cmbTheme.ItemsSource = new[]
            {
                new ComboOption("System", _locService.Get("ThemeSystemDesc")),
                new ComboOption("Dark", _locService.Get("ThemeDarkDesc")),
                new ComboOption("Light", _locService.Get("ThemeLightDesc"))
            };
        }

        private void LoadSettings()
        {
            _suppressLiveChanges = true;

            var s = _settingsService.CurrentSettings;

            SelectOption(cmbTheme, s.Theme, "System");
            SelectOption(cmbLanguage, s.Language, _locService.CurrentLanguage.ToString());

            txtFfmpegPath.Text = s.FFmpegPath;
            txtFfprobePath.Text = s.FFprobePath;
            txtDefaultOut.Text = s.DefaultOutputFolder;

            cmbVideoCodec.SelectedItem = s.DefaultVideoCodec;
            if (cmbVideoCodec.SelectedIndex < 0) cmbVideoCodec.SelectedIndex = 0;

            cmbHwAccel.SelectedItem = s.DefaultHwAccel;
            if (cmbHwAccel.SelectedIndex < 0) cmbHwAccel.SelectedIndex = 0;

            cmbPreset.SelectedItem = s.DefaultPreset;
            if (cmbPreset.SelectedIndex < 0) cmbPreset.SelectedIndex = 0;

            cmbAudioCodec.SelectedItem = s.DefaultAudioCodec;
            if (cmbAudioCodec.SelectedIndex < 0) cmbAudioCodec.SelectedIndex = 0;

            cmbAudioBitrate.SelectedItem = s.DefaultAudioBitrate;
            if (cmbAudioBitrate.SelectedIndex < 0) cmbAudioBitrate.SelectedIndex = 0;

            cmbContainer.SelectedItem = s.DefaultContainer;
            if (cmbContainer.SelectedIndex < 0) cmbContainer.SelectedIndex = 0;

            sliderCrf.Value = Math.Max(0, Math.Min(51, s.DefaultCrf));
            chkFastStart.IsChecked = s.EnableFastStart;
            chkDeleteIncomplete.IsChecked = s.DeleteIncompleteOutput;

            txtDbPath.Text = $"{_locService.Get("DatabaseLabel")}: {_dbService.DatabasePath}";
            txtLogsPath.Text = $"{_locService.Get("LogsFolderLabel")}: {LoggerService.Instance.LogsDirectory}";

            _suppressLiveChanges = false;
        }

        private static void SelectOption(ComboBox cb, string? value, string fallback)
        {
            string target = string.IsNullOrWhiteSpace(value) ? fallback : value;
            foreach (var item in cb.Items)
            {
                if (item is ComboOption opt && opt.Value.Equals(target, StringComparison.OrdinalIgnoreCase))
                {
                    cb.SelectedItem = item;
                    return;
                }
            }
            if (cb.Items.Count > 0) cb.SelectedIndex = 0;
        }

        private void cmbTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressLiveChanges) return;
            if (cmbTheme.SelectedItem is ComboOption opt)
            {
                _themeService.ApplyTheme(ThemeService.ParseMode(opt.Value));
            }
        }

        private void cmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressLiveChanges) return;
            if (cmbLanguage.SelectedItem is ComboOption opt)
            {
                var nextLang = opt.Value.Equals("Arabic", StringComparison.OrdinalIgnoreCase)
                    ? AppLanguage.Arabic
                    : AppLanguage.English;

                _locService.SetLanguage(nextLang);

                string selectedTheme = (cmbTheme.SelectedItem as ComboOption)?.Value ?? "System";
                _suppressLiveChanges = true;
                PopulateThemeDropdown();
                SelectOption(cmbTheme, selectedTheme, "System");
                txtDbPath.Text = $"{_locService.Get("DatabaseLabel")}: {_dbService.DatabasePath}";
            txtLogsPath.Text = $"{_locService.Get("LogsFolderLabel")}: {LoggerService.Instance.LogsDirectory}";
                _suppressLiveChanges = false;
            }
        }

        private void btnBrowseFfmpeg_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = _locService.Get("FfmpegPathLabel"),
                Filter = "FFmpeg Executable (ffmpeg.exe)|ffmpeg.exe|All Executables (*.exe)|*.exe"
            };

            if (ofd.ShowDialog(this) == true)
            {
                txtFfmpegPath.Text = ofd.FileName;
                string dir = Path.GetDirectoryName(ofd.FileName) ?? "";
                string probeCandidate = Path.Combine(dir, "ffprobe.exe");
                if (File.Exists(probeCandidate) && string.IsNullOrWhiteSpace(txtFfprobePath.Text))
                {
                    txtFfprobePath.Text = probeCandidate;
                }
            }
        }

        private void btnBrowseFfprobe_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = _locService.Get("FfprobePathLabel"),
                Filter = "FFprobe Executable (ffprobe.exe)|ffprobe.exe|All Executables (*.exe)|*.exe"
            };

            if (ofd.ShowDialog(this) == true)
            {
                txtFfprobePath.Text = ofd.FileName;
            }
        }

        private void btnAutoDetect_Click(object sender, RoutedEventArgs e)
        {
            string detectedFFmpeg = _ffmpegService.ResolveExecutable("ffmpeg.exe");
            string detectedFFprobe = _ffmpegService.ResolveExecutable("ffprobe.exe");

            if (!string.IsNullOrWhiteSpace(detectedFFmpeg))
            {
                txtFfmpegPath.Text = detectedFFmpeg;
                txtFfprobePath.Text = detectedFFprobe;
                MessageBox.Show(this, string.Format(_locService.Get("DlgDetectSuccessMsg"), detectedFFmpeg), _locService.Get("DlgDetectSuccessTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(this, _locService.Get("DlgDetectFailMsg"), _locService.Get("DlgDetectFailTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void btnBrowseOut_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = _locService.Get("DlgSelectFolderTitle"),
                CheckFileExists = false,
                FileName = "Select Folder"
            };

            if (ofd.ShowDialog(this) == true)
            {
                string? dir = Path.GetDirectoryName(ofd.FileName);
                if (!string.IsNullOrEmpty(dir))
                {
                    txtDefaultOut.Text = dir;
                }
            }
        }

        private void btnOpenLogs_Click(object sender, RoutedEventArgs e)
        {
            string logsDir = LoggerService.Instance.LogsDirectory;
            Directory.CreateDirectory(logsDir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{logsDir}\"") { UseShellExecute = true });
        }

        private void btnClearHistory_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, _locService.Get("DlgClearHistoryMsg"), _locService.Get("DlgClearHistoryTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                _dbService.ClearHistory();
                MessageBox.Show(this, _locService.Get("DlgHistoryClearedMsg"), _locService.Get("DlgClearedTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void btnSave_Click(object sender, RoutedEventArgs e)
        {
            var s = _settingsService.CurrentSettings;

            s.Theme = (cmbTheme.SelectedItem as ComboOption)?.Value ?? "System";
            s.Language = (cmbLanguage.SelectedItem as ComboOption)?.Value ?? "Arabic";
            s.FFmpegPath = txtFfmpegPath.Text.Trim();
            s.FFprobePath = txtFfprobePath.Text.Trim();
            s.DefaultOutputFolder = txtDefaultOut.Text.Trim();
            s.DefaultVideoCodec = cmbVideoCodec.SelectedItem?.ToString() ?? "libx264";
            s.DefaultHwAccel = cmbHwAccel.SelectedItem?.ToString() ?? "CPU";
            s.DefaultPreset = cmbPreset.SelectedItem?.ToString() ?? "slow";
            s.DefaultAudioCodec = cmbAudioCodec.SelectedItem?.ToString() ?? "AAC";
            s.DefaultAudioBitrate = cmbAudioBitrate.SelectedItem?.ToString() ?? "160k";
            s.DefaultContainer = cmbContainer.SelectedItem?.ToString() ?? "MP4";
            s.DefaultCrf = (int)Math.Round(sliderCrf.Value);
            s.EnableFastStart = chkFastStart.IsChecked == true;
            s.DeleteIncompleteOutput = chkDeleteIncomplete.IsChecked == true;

            _settingsService.SaveSettings(s);

            DialogResult = true;
            Close();
        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            // Restore previous appearance if user cancels
            _themeService.ApplyTheme(_initialTheme);
            _locService.SetLanguage(_initialLanguage);

            DialogResult = false;
            Close();
        }
    }
}
