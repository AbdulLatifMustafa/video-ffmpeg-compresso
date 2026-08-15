using System;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using FFmpegVideoCompressor.Data;
using FFmpegVideoCompressor.Models;
using FFmpegVideoCompressor.Services;

namespace FFmpegVideoCompressor.Views
{
    public partial class SettingsWindow : Window
    {
        private readonly SettingsService _settingsService;
        private readonly FFmpegService _ffmpegService;
        private readonly DatabaseService _dbService;

        public SettingsWindow(SettingsService settingsService, FFmpegService ffmpegService, DatabaseService dbService)
        {
            InitializeComponent();
            _settingsService = settingsService;
            _ffmpegService = ffmpegService;
            _dbService = dbService;

            PopulateDropdowns();
            LoadSettings();
        }

        private void PopulateDropdowns()
        {
            cmbVideoCodec.ItemsSource = new[] { "libx264", "libx265", "libvpx-vp9", "libaom-av1", "mpeg4" };
            cmbHwAccel.ItemsSource = new[] { "CPU", "NVIDIA NVENC", "Intel QSV", "AMD AMF", "Auto" };
            cmbPreset.ItemsSource = new[] { "ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow", "placebo" };
            cmbAudioCodec.ItemsSource = new[] { "AAC", "MP3", "Opus", "Vorbis", "Copy", "Disable Audio" };
            cmbAudioBitrate.ItemsSource = new[] { "64k", "96k", "128k", "160k", "192k", "256k", "320k" };
            cmbContainer.ItemsSource = new[] { "MP4", "MKV", "WebM", "MOV", "AVI" };
        }

        private void LoadSettings()
        {
            var s = _settingsService.CurrentSettings;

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

            txtDbPath.Text = $"Database File: {_dbService.DatabasePath}";
        }

        private void btnBrowseFfmpeg_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "Select ffmpeg.exe",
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
                Title = "Select ffprobe.exe",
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
                MessageBox.Show(this, $"FFmpeg detected successfully:\n{detectedFFmpeg}", "Auto-Detect Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(this, "Could not detect ffmpeg.exe automatically.\nPlease browse and select it manually.", "Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void btnBrowseOut_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "Select Output Folder",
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

        private void btnClearHistory_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "Are you sure you want to clear all history records from SQLite database?", "Confirm Clear History", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                _dbService.ClearHistory();
                MessageBox.Show(this, "History cleared successfully.", "Cleared", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void btnSave_Click(object sender, RoutedEventArgs e)
        {
            var s = _settingsService.CurrentSettings;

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
            DialogResult = false;
            Close();
        }
    }
}
