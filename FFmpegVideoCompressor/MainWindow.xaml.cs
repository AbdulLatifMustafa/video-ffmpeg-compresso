using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using FFmpegVideoCompressor.Data;
using FFmpegVideoCompressor.Helpers;
using FFmpegVideoCompressor.Models;
using FFmpegVideoCompressor.Services;
using FFmpegVideoCompressor.Views;

namespace FFmpegVideoCompressor
{
    public partial class MainWindow : Window
    {
        private readonly DatabaseService _dbService;
        private readonly SettingsService _settingsService;
        private readonly FFmpegService _ffmpegService;
        private readonly QueueManagerService _queueService;
        private readonly LocalizationService _locService;

        private VideoInfo? _currentVideoInfo;
        private CancellationTokenSource? _singleCts;
        private bool _isSingleCompressing = false;
        private string _lastSuccessfulOutputFile = string.Empty;
        private bool _suppressPreviewUpdate = false;

        public MainWindow()
        {
            InitializeComponent();

            _locService = LocalizationService.Instance;
            _dbService = DatabaseService.Instance;
            _settingsService = new SettingsService(_dbService);
            _ffmpegService = new FFmpegService();
            _queueService = new QueueManagerService(_dbService, _ffmpegService);

            // Hook Queue events
            _queueService.ItemStatusChanged += OnQueueItemStatusChanged;
            _queueService.ItemProgressUpdated += OnQueueItemProgressUpdated;
            _queueService.QueueStarted += () => Dispatcher.Invoke(() => UpdateQueueButtons(running: true));
            _queueService.QueueCompleted += () => Dispatcher.Invoke(() => UpdateQueueButtons(running: false));
            _queueService.LogMessage += (msg) => AppendLog($"[BATCH] {msg}");

            _settingsService.SettingsSaved += OnSettingsSaved;

            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Apply language from settings
            var langStr = _settingsService.CurrentSettings.Language;
            if (langStr == "Arabic" || langStr == "العربية")
            {
                _locService.SetLanguage(AppLanguage.Arabic);
                lblLanguageButtonText.Text = "🌐 English";
            }
            else
            {
                _locService.SetLanguage(AppLanguage.English);
                lblLanguageButtonText.Text = "🌐 العربية";
            }

            PopulateDropdowns();
            ApplySettingsToUi();
            navBtnSingle.IsChecked = true;

            await InitializeFFmpegAsync();
            LoadQueueFromDatabase();
            RefreshHistoryGrid();
            UpdateCommandPreview();
        }

        private void PopulateDropdowns()
        {
            _suppressPreviewUpdate = true;

            cmbHwAccel.ItemsSource = new[] { "CPU", "NVIDIA NVENC", "Intel QSV", "AMD AMF", "Auto" };
            cmbPreset.ItemsSource = new[] { "ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow", "placebo" };
            cmbTune.ItemsSource = new[] { "None", "film", "animation", "grain", "stillimage", "fastdecode", "zerolatency" };
            cmbResolution.ItemsSource = new[]
            {
                "Original",
                "1080x1920 (YouTube Shorts / 9:16)",
                "720x1280 (Shorts 720p / 9:16)",
                "2160x3840 (Shorts 4K / 9:16)",
                "1920x1080 (YouTube 1080p / 16:9)",
                "1280x720 (YouTube 720p / 16:9)",
                "2560x1440 (YouTube 2K / 16:9)",
                "3840x2160 (YouTube 4K / 16:9)",
                "854x480 (480p SD / 16:9)",
                "640x360 (360p SD / 16:9)",
                "1080x1080 (Square 1:1 / Instagram)",
                "720x720 (Square 1:1)"
            };

            cmbScaleMode.ItemsSource = new[]
            {
                "Full Screen (Crop to Fill - ملء الشاشة 9:16)",
                "Full Screen - Left Focus (التركيز على اليسار)",
                "Full Screen - Right Focus (التركيز على اليمين)",
                "Blurred Background (خلفية ضبابية)",
                "Fit (Letterbox/Pillarbox - أشرطة سوداء)",
                "Stretch (تمديد مباشر)"
            };

            cmbFps.ItemsSource = new[] { "Original", "24", "25", "30", "50", "60" };

            cmbAudioCodec.ItemsSource = new[] { "AAC", "MP3", "Opus", "Vorbis", "Copy", "Disable Audio" };
            cmbAudioBitrate.ItemsSource = new[] { "64k", "96k", "128k", "160k", "192k", "256k", "320k" };
            cmbAudioSampleRate.ItemsSource = new[] { "Original", "44100", "48000", "96000" };
            cmbContainer.ItemsSource = new[] { "MP4", "MKV", "WebM", "MOV", "AVI" };

            _suppressPreviewUpdate = false;
        }

        #region Navigation

        private void navBtn_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded || navBtnSingle == null || viewSingle == null || viewQueue == null || viewHistory == null || viewCaps == null || lblSectionTitle == null) return;

            if (navBtnSingle.IsChecked == true)
            {
                viewSingle.Visibility = Visibility.Visible;
                viewQueue.Visibility = Visibility.Collapsed;
                viewHistory.Visibility = Visibility.Collapsed;
                viewCaps.Visibility = Visibility.Collapsed;
                lblSectionTitle.Text = _locService.Get("SectionSingle");
            }
            else if (navBtnQueue.IsChecked == true)
            {
                viewSingle.Visibility = Visibility.Collapsed;
                viewQueue.Visibility = Visibility.Visible;
                viewHistory.Visibility = Visibility.Collapsed;
                viewCaps.Visibility = Visibility.Collapsed;
                lblSectionTitle.Text = _locService.Get("SectionQueue");
                RefreshQueueGrid();
            }
            else if (navBtnHistory.IsChecked == true)
            {
                viewSingle.Visibility = Visibility.Collapsed;
                viewQueue.Visibility = Visibility.Collapsed;
                viewHistory.Visibility = Visibility.Visible;
                viewCaps.Visibility = Visibility.Collapsed;
                lblSectionTitle.Text = _locService.Get("SectionHistory");
                RefreshHistoryGrid();
            }
            else if (navBtnCaps.IsChecked == true)
            {
                viewSingle.Visibility = Visibility.Collapsed;
                viewQueue.Visibility = Visibility.Collapsed;
                viewHistory.Visibility = Visibility.Collapsed;
                viewCaps.Visibility = Visibility.Visible;
                lblSectionTitle.Text = _locService.Get("SectionCaps");
            }
            else if (navBtnSettings.IsChecked == true)
            {
                // Open modal settings window
                var dlg = new SettingsWindow(_settingsService, _ffmpegService, _dbService)
                {
                    Owner = this
                };
                if (dlg.ShowDialog() == true)
                {
                    ApplySettingsToUi();
                    InitializeFFmpegAsync().ConfigureAwait(false);
                }

                // Return back to single tab
                navBtnSingle.IsChecked = true;
            }
        }

        #endregion

        #region Language & Header

        private void btnLanguageToggle_Click(object sender, RoutedEventArgs e)
        {
            var nextLang = _locService.CurrentLanguage == AppLanguage.Arabic 
                ? AppLanguage.English 
                : AppLanguage.Arabic;

            _locService.SetLanguage(nextLang);
            lblLanguageButtonText.Text = nextLang == AppLanguage.Arabic ? "🌐 English" : "🌐 العربية";

            // Update active section title
            if (navBtnQueue.IsChecked == true)
                lblSectionTitle.Text = _locService.Get("SectionQueue");
            else if (navBtnHistory.IsChecked == true)
                lblSectionTitle.Text = _locService.Get("SectionHistory");
            else if (navBtnCaps.IsChecked == true)
                lblSectionTitle.Text = _locService.Get("SectionCaps");
            else
                lblSectionTitle.Text = _locService.Get("SectionSingle");

            // Save to settings
            var s = _settingsService.CurrentSettings;
            s.Language = nextLang.ToString();
            _settingsService.SaveSettings(s);

            UpdateMetadataChips();
        }

        private void btnOpenOutputFolder_Click(object sender, RoutedEventArgs e)
        {
            string folder = txtOutputFolder.Text.Trim();
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            {
                folder = _settingsService.CurrentSettings.DefaultOutputFolder;
            }

            if (Directory.Exists(folder))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
            }
            else
            {
                MessageBox.Show(this, "Output folder does not exist yet.", "Folder Missing", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        #endregion

        #region FFmpeg Detection & Initialization

        private async Task InitializeFFmpegAsync()
        {
            lblFfmpegStatus.Text = _locService.Get("FfmpegDetecting");
            dotFfmpegStatus.Fill = (SolidColorBrush)FindResource("BrushWarning");

            var settings = _settingsService.CurrentSettings;
            bool ready = await _ffmpegService.InitializeAsync(settings.FFmpegPath, settings.FFprobePath);

            if (ready)
            {
                lblFfmpegStatus.Text = $"{_locService.Get("FfmpegReady")} ({_ffmpegService.Capabilities.FFmpegVersion})";
                dotFfmpegStatus.Fill = (SolidColorBrush)FindResource("BrushSuccess");
                btnStart.IsEnabled = true;

                PopulateDynamicCapabilities();
            }
            else
            {
                lblFfmpegStatus.Text = _locService.Get("FfmpegNotFound");
                dotFfmpegStatus.Fill = (SolidColorBrush)FindResource("BrushDanger");
                btnStart.IsEnabled = false;

                AppendLog("[WARN] FFmpeg was not detected automatically. Please open Settings and set the FFmpeg path or place ffmpeg.exe in the application folder.");
            }
        }

        private void PopulateDynamicCapabilities()
        {
            var caps = _ffmpegService.Capabilities;

            _suppressPreviewUpdate = true;

            string prevCodec = cmbVideoCodec.SelectedItem?.ToString() ?? _settingsService.CurrentSettings.DefaultVideoCodec;
            
            var videoCodecs = new List<string> { "libx264", "libx265", "libvpx-vp9", "libaom-av1", "mpeg4" };
            if (caps.HasNvencH264) videoCodecs.Add("h264_nvenc");
            if (caps.HasNvencHevc) videoCodecs.Add("hevc_nvenc");
            if (caps.HasNvencAv1) videoCodecs.Add("av1_nvenc");
            if (caps.HasQsvH264) videoCodecs.Add("h264_qsv");
            if (caps.HasQsvHevc) videoCodecs.Add("hevc_qsv");
            if (caps.HasAmfH264) videoCodecs.Add("h264_amf");
            if (caps.HasAmfHevc) videoCodecs.Add("hevc_amf");

            cmbVideoCodec.ItemsSource = videoCodecs;
            cmbVideoCodec.SelectedItem = videoCodecs.Contains(prevCodec) ? prevCodec : videoCodecs.FirstOrDefault();

            // Capabilities Tab text
            lblCapsFfmpegPath.Text = $"FFmpeg: {_ffmpegService.FFmpegPath} | FFprobe: {_ffmpegService.FFprobePath}";
            lblCapsVersion.Text = $"Version: {caps.FFmpegVersion}";
            lblCapsDb.Text = $"Database: {_dbService.DatabasePath}";

            txtCapsVideo.Text = string.Join(Environment.NewLine, caps.VideoEncoders.OrderBy(x => x));
            txtCapsAudio.Text = string.Join(Environment.NewLine, caps.AudioEncoders.OrderBy(x => x));
            txtCapsHw.Text = caps.HardwareAccelerators.Count > 0 
                ? string.Join(Environment.NewLine, caps.HardwareAccelerators.OrderBy(x => x)) 
                : "No hardware accelerators reported by ffmpeg -hwaccels";

            _suppressPreviewUpdate = false;
        }

        private void ApplySettingsToUi()
        {
            _suppressPreviewUpdate = true;

            var s = _settingsService.CurrentSettings;

            if (string.IsNullOrWhiteSpace(txtOutputFolder.Text))
            {
                txtOutputFolder.Text = !string.IsNullOrWhiteSpace(s.DefaultOutputFolder) 
                    ? s.DefaultOutputFolder 
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            }

            SetComboValue(cmbHwAccel, s.DefaultHwAccel, "CPU");
            sliderCrf.Value = Math.Max(0, Math.Min(51, s.DefaultCrf));
            SetComboValue(cmbPreset, s.DefaultPreset, "slow");
            SetComboValue(cmbTune, "None", "None");
            SetComboValue(cmbPixFmt, "yuv420p", "yuv420p");
            SetComboValue(cmbResolution, "Original", "Original");
            SetComboValue(cmbScaleMode, "Fit (Letterbox/Pillarbox)", "Fit (Letterbox/Pillarbox)");
            SetComboValue(cmbFps, "Original", "Original");

            SetComboValue(cmbAudioCodec, s.DefaultAudioCodec, "AAC");
            SetComboValue(cmbAudioBitrate, s.DefaultAudioBitrate, "160k");
            SetComboValue(cmbAudioSampleRate, "Original", "Original");
            SetComboValue(cmbContainer, s.DefaultContainer, "MP4");

            chkFastStart.IsChecked = s.EnableFastStart;

            _suppressPreviewUpdate = false;
        }

        private static void SetComboValue(ComboBox cb, string? value, string defaultValue)
        {
            if (cb == null) return;
            string val = string.IsNullOrWhiteSpace(value) ? defaultValue : value;

            foreach (var item in cb.Items)
            {
                string? itemStr = item?.ToString();
                if (itemStr != null && (itemStr.Equals(val, StringComparison.OrdinalIgnoreCase) || 
                                        itemStr.StartsWith(val, StringComparison.OrdinalIgnoreCase) ||
                                        val.StartsWith(itemStr, StringComparison.OrdinalIgnoreCase)))
                {
                    cb.SelectedItem = item;
                    return;
                }
            }

            if (cb.SelectedIndex < 0 && cb.Items.Count > 0) cb.SelectedIndex = 0;
        }

        #endregion

        #region Drag & Drop & Input Probing

        private void Window_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
        }

        private void Window_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                if (files.Length == 1)
                {
                    txtInputPath.Text = files[0];
                    navBtnSingle.IsChecked = true;
                }
                else
                {
                    foreach (var file in files)
                    {
                        if (IsVideoFile(file))
                        {
                            var settings = BuildCurrentSettings();
                            _queueService.AddItem(file, settings);
                        }
                    }
                    RefreshQueueGrid();
                    navBtnQueue.IsChecked = true;
                }
            }
        }

        private void btnBrowseInput_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "Select Video File",
                Filter = "Video Files (*.mp4;*.mkv;*.mov;*.avi;*.webm;*.flv;*.ts;*.m4v)|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.flv;*.ts;*.m4v|All Files (*.*)|*.*",
                CheckFileExists = true
            };

            if (ofd.ShowDialog(this) == true)
            {
                txtInputPath.Text = ofd.FileName;
            }
        }

        private async void txtInputPath_TextChanged(object sender, TextChangedEventArgs e)
        {
            string path = txtInputPath.Text.Trim();
            if (File.Exists(path))
            {
                SuggestOutputNames(path);
                await AnalyzeInputVideoAsync(path);
            }
            else
            {
                ClearMetadataDisplay();
            }
            UpdateCommandPreview();
        }

        private async void btnProbe_Click(object sender, RoutedEventArgs e)
        {
            string path = txtInputPath.Text.Trim();
            if (File.Exists(path))
            {
                await AnalyzeInputVideoAsync(path);
            }
            else
            {
                MessageBox.Show(this, "Please select an existing video file first.", "No File", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async Task AnalyzeInputVideoAsync(string filePath)
        {
            if (!_ffmpegService.IsConfigured || string.IsNullOrWhiteSpace(_ffmpegService.FFprobePath))
            {
                chipSize.Text = $"Size: {FileSizeHelper.FormatBytes(new FileInfo(filePath).Length)}";
                return;
            }

            chipSize.Text = "Analyzing...";

            try
            {
                var ffprobe = new FFprobeService(_ffmpegService.FFprobePath);
                _currentVideoInfo = await ffprobe.GetVideoInfoAsync(filePath);
                UpdateMetadataChips();
            }
            catch (Exception ex)
            {
                chipSize.Text = "Error analyzing";
                AppendLog($"[PROBE ERROR] {ex.Message}");
            }
        }

        private void UpdateMetadataChips()
        {
            if (_currentVideoInfo != null)
            {
                chipSize.Text = $"{_locService.Get("MetaSize")}: {FileSizeHelper.FormatBytes(_currentVideoInfo.FileSizeBytes)}";
                chipRes.Text = $"{_locService.Get("MetaRes")}: {_currentVideoInfo.Resolution}";
                chipDuration.Text = $"{_locService.Get("MetaDuration")}: {_currentVideoInfo.FormattedDuration}";
                chipFps.Text = $"{_locService.Get("MetaFps")}: {_currentVideoInfo.FormattedFps} fps";
                chipVideo.Text = $"{_locService.Get("MetaVideo")}: {_currentVideoInfo.VideoCodec}";
                chipAudio.Text = $"{_locService.Get("MetaAudio")}: {_currentVideoInfo.AudioCodec}";
            }
            else
            {
                ClearMetadataDisplay();
            }
        }

        private void ClearMetadataDisplay()
        {
            _currentVideoInfo = null;
            chipSize.Text = $"{_locService.Get("MetaSize")}: —";
            chipRes.Text = $"{_locService.Get("MetaRes")}: —";
            chipDuration.Text = $"{_locService.Get("MetaDuration")}: —";
            chipFps.Text = $"{_locService.Get("MetaFps")}: —";
            chipVideo.Text = $"{_locService.Get("MetaVideo")}: —";
            chipAudio.Text = $"{_locService.Get("MetaAudio")}: —";
        }

        private void SuggestOutputNames(string inputPath)
        {
            string dir = Path.GetDirectoryName(inputPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (string.IsNullOrWhiteSpace(txtOutputFolder.Text))
            {
                txtOutputFolder.Text = dir;
            }

            string baseName = Path.GetFileNameWithoutExtension(inputPath);
            string container = cmbContainer.SelectedItem?.ToString()?.ToLowerInvariant() ?? "mp4";
            txtOutputFileName.Text = $"{baseName}_compressed.{container}";
        }

        #endregion

        #region Setting Changed Handlers & Presets

        private void OnSettingChanged(object sender, RoutedEventArgs e)
        {
            UpdateCommandPreview();
        }

        private void OnSettingChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateCommandPreview();
        }

        private void OnSettingChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCommandPreview();
        }

        private void sliderCrf_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            UpdateCommandPreview();
        }

        private void cmbHwAccel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string hw = cmbHwAccel.SelectedItem?.ToString() ?? "CPU";
            if (hw == "NVIDIA NVENC")
            {
                SetComboValue(cmbPreset, "p4", "medium");
            }
            UpdateCommandPreview();
        }

        private void cmbResolution_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateCommandPreview();
        }

        private void cmbFps_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateCommandPreview();
        }

        private void cmbAudioCodec_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string ac = cmbAudioCodec.SelectedItem?.ToString() ?? "AAC";
            bool isCopyOrDisabled = ac == "Copy" || ac == "Disable Audio";
            if (cmbAudioBitrate != null) cmbAudioBitrate.IsEnabled = !isCopyOrDisabled;
            if (cmbAudioSampleRate != null) cmbAudioSampleRate.IsEnabled = !isCopyOrDisabled;
            UpdateCommandPreview();
        }

        private void cmbContainer_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string container = cmbContainer.SelectedItem?.ToString()?.ToLowerInvariant() ?? "mp4";
            string currentName = txtOutputFileName?.Text.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(currentName))
            {
                string baseName = Path.GetFileNameWithoutExtension(currentName);
                txtOutputFileName!.Text = $"{baseName}.{container}";
            }
            UpdateCommandPreview();
        }

        private void btnBrowseOutputFolder_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "Select Destination Output Folder",
                CheckFileExists = false,
                FileName = "Select Folder"
            };

            if (ofd.ShowDialog(this) == true)
            {
                string? dir = Path.GetDirectoryName(ofd.FileName);
                if (!string.IsNullOrEmpty(dir))
                {
                    txtOutputFolder.Text = dir;
                    UpdateCommandPreview();
                }
            }
        }

        private void btnPresetYt_Click(object sender, RoutedEventArgs e)
        {
            _suppressPreviewUpdate = true;
            SetComboValue(cmbVideoCodec, "libx264", "libx264");
            SetComboValue(cmbHwAccel, "CPU", "CPU");
            sliderCrf.Value = 20;
            SetComboValue(cmbPreset, "medium", "medium");
            SetComboValue(cmbTune, "None", "None");
            SetComboValue(cmbResolution, "1920x1080", "1920x1080");
            SetComboValue(cmbScaleMode, "Fit (Letterbox/Pillarbox)", "Fit (Letterbox/Pillarbox)");
            SetComboValue(cmbFps, "Original", "Original");
            SetComboValue(cmbAudioCodec, "AAC", "AAC");
            SetComboValue(cmbAudioBitrate, "192k", "192k");
            SetComboValue(cmbContainer, "MP4", "MP4");
            chkFastStart.IsChecked = true;
            _suppressPreviewUpdate = false;
            UpdateCommandPreview();
            AppendLog("[PRESET] Applied 'YouTube Landscape (1080p / 16:9)' preset.");
        }

        private void btnPresetShorts_Click(object sender, RoutedEventArgs e)
        {
            _suppressPreviewUpdate = true;
            SetComboValue(cmbVideoCodec, "libx264", "libx264");
            SetComboValue(cmbHwAccel, "CPU", "CPU");
            sliderCrf.Value = 20;
            SetComboValue(cmbPreset, "medium", "medium");
            SetComboValue(cmbTune, "None", "None");
            SetComboValue(cmbResolution, "1080x1920", "1080x1920");
            SetComboValue(cmbScaleMode, "Full Screen", "Full Screen (Crop to Fill - ملء الشاشة 9:16)");
            SetComboValue(cmbFps, "Original", "Original");
            SetComboValue(cmbAudioCodec, "AAC", "AAC");
            SetComboValue(cmbAudioBitrate, "192k", "192k");
            SetComboValue(cmbContainer, "MP4", "MP4");
            chkFastStart.IsChecked = true;
            _suppressPreviewUpdate = false;
            UpdateCommandPreview();
            AppendLog("[PRESET] Applied 'YouTube Shorts (1080x1920 / 9:16 Full Screen)' preset.");
        }

        private void btnPresetHq_Click(object sender, RoutedEventArgs e)
        {
            _suppressPreviewUpdate = true;
            SetComboValue(cmbVideoCodec, "libx265", "libx265");
            SetComboValue(cmbHwAccel, "CPU", "CPU");
            sliderCrf.Value = 18;
            SetComboValue(cmbPreset, "slow", "slow");
            SetComboValue(cmbTune, "None", "None");
            SetComboValue(cmbResolution, "Original", "Original");
            SetComboValue(cmbScaleMode, "Fit (Letterbox/Pillarbox)", "Fit (Letterbox/Pillarbox)");
            SetComboValue(cmbFps, "Original", "Original");
            SetComboValue(cmbAudioCodec, "AAC", "AAC");
            SetComboValue(cmbAudioBitrate, "192k", "192k");
            SetComboValue(cmbContainer, "MP4", "MP4");
            chkFastStart.IsChecked = true;
            _suppressPreviewUpdate = false;
            UpdateCommandPreview();
            AppendLog("[PRESET] Applied 'High Quality' (H.265 Slow CRF 18) preset.");
        }

        private void btnPresetSmall_Click(object sender, RoutedEventArgs e)
        {
            _suppressPreviewUpdate = true;
            SetComboValue(cmbVideoCodec, "libx265", "libx265");
            SetComboValue(cmbHwAccel, "CPU", "CPU");
            sliderCrf.Value = 26;
            SetComboValue(cmbPreset, "slow", "slow");
            SetComboValue(cmbTune, "None", "None");
            SetComboValue(cmbResolution, "Original", "Original");
            SetComboValue(cmbScaleMode, "Fit (Letterbox/Pillarbox)", "Fit (Letterbox/Pillarbox)");
            SetComboValue(cmbFps, "Original", "Original");
            SetComboValue(cmbAudioCodec, "AAC", "AAC");
            SetComboValue(cmbAudioBitrate, "128k", "128k");
            SetComboValue(cmbContainer, "MP4", "MP4");
            chkFastStart.IsChecked = true;
            _suppressPreviewUpdate = false;
            UpdateCommandPreview();
            AppendLog("[PRESET] Applied 'Small File' (H.265 CRF 26) preset.");
        }

        private void btnPresetFast_Click(object sender, RoutedEventArgs e)
        {
            _suppressPreviewUpdate = true;
            SetComboValue(cmbVideoCodec, "libx264", "libx264");
            SetComboValue(cmbHwAccel, "CPU", "CPU");
            sliderCrf.Value = 23;
            SetComboValue(cmbPreset, "fast", "fast");
            SetComboValue(cmbTune, "None", "None");
            SetComboValue(cmbResolution, "Original", "Original");
            SetComboValue(cmbScaleMode, "Fit (Letterbox/Pillarbox)", "Fit (Letterbox/Pillarbox)");
            SetComboValue(cmbFps, "Original", "Original");
            SetComboValue(cmbAudioCodec, "AAC", "AAC");
            SetComboValue(cmbAudioBitrate, "128k", "128k");
            SetComboValue(cmbContainer, "MP4", "MP4");
            chkFastStart.IsChecked = true;
            _suppressPreviewUpdate = false;
            UpdateCommandPreview();
            AppendLog("[PRESET] Applied 'Fast Encode' (H.264 Fast) preset.");
        }

        private void btnPresetInstagram_Click(object sender, RoutedEventArgs e)
        {
            _suppressPreviewUpdate = true;
            SetComboValue(cmbVideoCodec, "libx264", "libx264");
            SetComboValue(cmbHwAccel, "CPU", "CPU");
            sliderCrf.Value = 20;
            SetComboValue(cmbPreset, "medium", "medium");
            SetComboValue(cmbTune, "None", "None");
            SetComboValue(cmbResolution, "1080x1080", "1080x1080");
            SetComboValue(cmbScaleMode, "Fit (Letterbox/Pillarbox)", "Fit (Letterbox/Pillarbox)");
            SetComboValue(cmbFps, "Original", "Original");
            SetComboValue(cmbAudioCodec, "AAC", "AAC");
            SetComboValue(cmbAudioBitrate, "160k", "160k");
            SetComboValue(cmbContainer, "MP4", "MP4");
            chkFastStart.IsChecked = true;
            _suppressPreviewUpdate = false;
            UpdateCommandPreview();
            AppendLog("[PRESET] Applied 'Instagram Square (1080x1080 / 1:1)' preset.");
        }

        #endregion

        #region Command Building & Preview

        private CompressionSettings BuildCurrentSettings()
        {
            var s = new CompressionSettings
            {
                VideoCodec = cmbVideoCodec.SelectedItem?.ToString() ?? "libx264",
                HwAccel = cmbHwAccel.SelectedItem?.ToString() ?? "CPU",
                Crf = (int)Math.Round(sliderCrf.Value),
                Preset = cmbPreset.SelectedItem?.ToString() ?? "slow",
                Tune = cmbTune.SelectedItem?.ToString() ?? "None",
                PixelFormat = cmbPixFmt.SelectedItem?.ToString() ?? "yuv420p",
                Resolution = cmbResolution.SelectedItem?.ToString() ?? "Original",
                ScaleMode = cmbScaleMode?.SelectedItem?.ToString() ?? "Fit",
                Fps = cmbFps.SelectedItem?.ToString() ?? "Original",
                AudioCodec = cmbAudioCodec.SelectedItem?.ToString() ?? "AAC",
                AudioBitrate = cmbAudioBitrate.SelectedItem?.ToString() ?? "160k",
                AudioSampleRate = cmbAudioSampleRate.SelectedItem?.ToString() ?? "Original",
                ContainerFormat = cmbContainer.SelectedItem?.ToString() ?? "MP4",
                OutputFolder = txtOutputFolder.Text.Trim(),
                OutputFileName = txtOutputFileName.Text.Trim(),
                AdditionalArguments = txtAdditionalArgs.Text.Trim(),
                EnableFastStart = chkFastStart.IsChecked == true
            };
            return s;
        }

        private void UpdateCommandPreview()
        {
            if (_suppressPreviewUpdate || txtCmdPreview == null) return;

            try
            {
                var settings = BuildCurrentSettings();
                string input = txtInputPath.Text.Trim();
                string output = settings.GetFullOutputPath();

                txtCmdPreview.Text = CommandBuilder.BuildPreviewCommand(input, output, settings);
            }
            catch (Exception ex)
            {
                txtCmdPreview.Text = $"Error: {ex.Message}";
            }
        }

        private void btnCopyCmd_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(txtCmdPreview.Text))
            {
                Clipboard.SetText(txtCmdPreview.Text);
                MessageBox.Show(this, "Command copied to clipboard!", "Copied", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        #endregion

        #region Single File Execution

        private async void btnStart_Click(object sender, RoutedEventArgs e)
        {
            if (_isSingleCompressing) return;

            string inputPath = txtInputPath.Text.Trim();
            if (string.IsNullOrWhiteSpace(inputPath) || !File.Exists(inputPath))
            {
                MessageBox.Show(this, "Please select an existing video file.", "File Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!_ffmpegService.IsConfigured)
            {
                MessageBox.Show(this, "FFmpeg is not configured. Please check Settings.", "FFmpeg Missing", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var settings = BuildCurrentSettings();
            string outputPath = settings.GetFullOutputPath();

            if (string.IsNullOrWhiteSpace(outputPath))
            {
                MessageBox.Show(this, "Please specify an output folder and filename.", "Output Destination Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.Equals(Path.GetFullPath(inputPath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "Output file cannot be the same as the input file!", "Path Conflict", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_currentVideoInfo == null)
            {
                await AnalyzeInputVideoAsync(inputPath);
            }

            _isSingleCompressing = true;
            btnStart.IsEnabled = false;
            btnCancel.IsEnabled = true;
            btnAddToQueue.IsEnabled = false;
            borderResults.Visibility = Visibility.Collapsed;
            progressBar.Value = 0;
            lblProgressPercentage.Text = "0.0%";
            lblProgressMetrics.Text = "Starting compression...";

            _singleCts = new CancellationTokenSource();
            var compressor = new CompressionService(_ffmpegService.FFmpegPath);

            compressor.ProgressUpdated += (prog) =>
            {
                Dispatcher.Invoke(() =>
                {
                    progressBar.Value = Math.Max(0, Math.Min(100, prog.Percentage));
                    lblProgressPercentage.Text = $"{prog.Percentage:0.0}%";
                    lblProgressMetrics.Text = prog.StatusSummary;
                });
            };

            compressor.LogReceived += (log) =>
            {
                AppendLog(log);
            };

            try
            {
                var result = await compressor.CompressAsync(
                    inputPath, 
                    outputPath, 
                    settings, 
                    _currentVideoInfo, 
                    deleteIncompleteOnCancel: _settingsService.CurrentSettings.DeleteIncompleteOutput, 
                    cancellationToken: _singleCts.Token);

                if (result.Success)
                {
                    _lastSuccessfulOutputFile = outputPath;
                    progressBar.Value = 100;
                    lblProgressPercentage.Text = "100%";
                    lblProgressMetrics.Text = $"Finished in {result.Duration:mm\\:ss}";

                    // Results banner
                    borderResults.Visibility = Visibility.Visible;
                    lblResultStats.Text = $"Input: {FileSizeHelper.FormatBytes(result.InputSizeBytes)}  ➔  Output: {FileSizeHelper.FormatBytes(result.OutputSizeBytes)}  |  Saved: {FileSizeHelper.FormatBytes(result.SavedBytes)} ({result.ReductionPercentage:0.0}%)";

                    // Save SQLite History
                    string summary = $"{settings.VideoCodec}, CRF {settings.Crf}, {settings.Preset}, {settings.AudioCodec}";
                    _dbService.AddHistory(result, summary);
                    RefreshHistoryGrid();
                }
                else if (result.Cancelled)
                {
                    lblProgressMetrics.Text = "Compression cancelled.";
                    AppendLog("[INFO] Operation cancelled by user.");
                }
                else
                {
                    lblProgressMetrics.Text = "Compression failed!";
                    MessageBox.Show(this, $"Compression failed:\n\n{result.ErrorMessage}", "FFmpeg Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                lblProgressMetrics.Text = "Error!";
                MessageBox.Show(this, $"Unexpected error:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isSingleCompressing = false;
                btnStart.IsEnabled = true;
                btnCancel.IsEnabled = false;
                btnAddToQueue.IsEnabled = true;
                _singleCts?.Dispose();
                _singleCts = null;
            }
        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_isSingleCompressing && _singleCts != null)
            {
                btnCancel.IsEnabled = false;
                lblProgressMetrics.Text = "Cancelling...";
                _singleCts.Cancel();
            }
        }

        private void btnAddToQueue_Click(object sender, RoutedEventArgs e)
        {
            string inputPath = txtInputPath.Text.Trim();
            if (string.IsNullOrWhiteSpace(inputPath) || !File.Exists(inputPath))
            {
                MessageBox.Show(this, "Please select an existing video file first.", "No File", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var settings = BuildCurrentSettings();
            _queueService.AddItem(inputPath, settings, _currentVideoInfo);
            RefreshQueueGrid();
            navBtnQueue.IsChecked = true;
        }

        private void btnOpenResultFile_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_lastSuccessfulOutputFile) && File.Exists(_lastSuccessfulOutputFile))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(_lastSuccessfulOutputFile) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"Could not open file: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void btnOpenResultFolder_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_lastSuccessfulOutputFile) && File.Exists(_lastSuccessfulOutputFile))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_lastSuccessfulOutputFile}\"") { UseShellExecute = true });
            }
        }

        #endregion

        #region Batch Queue Management

        private void LoadQueueFromDatabase()
        {
            _queueService.LoadPendingFromDatabase();
            RefreshQueueGrid();
        }

        private void RefreshQueueGrid()
        {
            dgvQueue.ItemsSource = null;
            dgvQueue.ItemsSource = _queueService.Items.ToList();
        }

        private void OnQueueItemStatusChanged(QueueItem item)
        {
            Dispatcher.Invoke(RefreshQueueGrid);
        }

        private void OnQueueItemProgressUpdated(QueueItem item, CompressionProgress prog)
        {
            Dispatcher.Invoke(RefreshQueueGrid);
        }

        private void btnAddFilesQueue_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "Add Videos to Queue",
                Filter = "Video Files (*.mp4;*.mkv;*.mov;*.avi;*.webm;*.flv;*.ts;*.m4v)|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.flv;*.ts;*.m4v|All Files (*.*)|*.*",
                Multiselect = true
            };

            if (ofd.ShowDialog(this) == true)
            {
                var settings = BuildCurrentSettings();
                foreach (var file in ofd.FileNames)
                {
                    _queueService.AddItem(file, settings);
                }
                RefreshQueueGrid();
            }
        }

        private void btnAddFolderQueue_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "Select Folder with Videos",
                CheckFileExists = false,
                FileName = "Select Folder"
            };

            if (ofd.ShowDialog(this) == true)
            {
                string? dir = Path.GetDirectoryName(ofd.FileName);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mkv", ".mov", ".avi", ".webm", ".flv", ".ts", ".m4v" };
                    var files = Directory.GetFiles(dir, "*.*", SearchOption.TopDirectoryOnly)
                                         .Where(f => extensions.Contains(Path.GetExtension(f)))
                                         .ToList();

                    if (files.Count == 0)
                    {
                        MessageBox.Show(this, "No supported video files found in folder.", "No Videos Found", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    var settings = BuildCurrentSettings();
                    foreach (var file in files)
                    {
                        _queueService.AddItem(file, settings);
                    }
                    RefreshQueueGrid();
                    MessageBox.Show(this, $"Added {files.Count} video files to queue.", "Added", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        private void btnRemoveQueue_Click(object sender, RoutedEventArgs e)
        {
            if (dgvQueue.SelectedItem is QueueItem item)
            {
                _queueService.RemoveItem(item.Id);
                RefreshQueueGrid();
            }
        }

        private void btnStartQueue_Click(object sender, RoutedEventArgs e)
        {
            if (!_ffmpegService.IsConfigured)
            {
                MessageBox.Show(this, "FFmpeg is not configured. Please check Settings.", "FFmpeg Missing", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            _queueService.StartQueue();
        }

        private void btnPauseQueue_Click(object sender, RoutedEventArgs e)
        {
            if (_queueService.IsPaused)
            {
                _queueService.ResumeQueue();
                lblPauseQueue.Text = _locService.Get("Pause");
            }
            else
            {
                _queueService.PauseQueue();
                lblPauseQueue.Text = _locService.Get("Resume");
            }
        }

        private void btnStopQueue_Click(object sender, RoutedEventArgs e)
        {
            _queueService.StopQueue();
        }

        private void btnRetryFailed_Click(object sender, RoutedEventArgs e)
        {
            _queueService.RetryFailed();
            RefreshQueueGrid();
        }

        private void btnClearCompleted_Click(object sender, RoutedEventArgs e)
        {
            _queueService.ClearCompleted();
            RefreshQueueGrid();
        }

        private void btnClearQueueAll_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "Clear all queue items?", "Clear Queue", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                _queueService.ClearAll();
                RefreshQueueGrid();
            }
        }

        private void UpdateQueueButtons(bool running)
        {
            btnStartQueue.IsEnabled = !running;
            btnStopQueue.IsEnabled = running;
            btnAddFilesQueue.IsEnabled = !running;
            btnAddFolderQueue.IsEnabled = !running;
        }

        #endregion

        #region History Management

        private void RefreshHistoryGrid()
        {
            dgvHistory.ItemsSource = null;
            dgvHistory.ItemsSource = _dbService.GetHistory(150);
        }

        private void btnRefreshHistory_Click(object sender, RoutedEventArgs e)
        {
            RefreshHistoryGrid();
        }

        private void btnPlayHistory_Click(object sender, RoutedEventArgs e)
        {
            if (dgvHistory.SelectedItem is HistoryRecord h && File.Exists(h.OutputPath))
            {
                Process.Start(new ProcessStartInfo(h.OutputPath) { UseShellExecute = true });
            }
        }

        private void btnOpenHistoryDir_Click(object sender, RoutedEventArgs e)
        {
            if (dgvHistory.SelectedItem is HistoryRecord h && File.Exists(h.OutputPath))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{h.OutputPath}\"") { UseShellExecute = true });
            }
        }

        private void btnClearHistoryGrid_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "Clear all history from SQLite database?", "Confirm Clear", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                _dbService.ClearHistory();
                RefreshHistoryGrid();
            }
        }

        #endregion

        #region Capabilities & Logging

        private async void btnReScanCaps_Click(object sender, RoutedEventArgs e)
        {
            await InitializeFFmpegAsync();
            MessageBox.Show(this, "Capabilities re-scanned.", "Done", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void OnSettingsSaved(AppSettings settings)
        {
            Dispatcher.Invoke(() =>
            {
                ApplySettingsToUi();
                UpdateCommandPreview();
            });
        }

        private void AppendLog(string message)
        {
            Dispatcher.Invoke(() =>
            {
                if (txtLog.Text.Length > 30000)
                {
                    txtLog.Clear();
                }

                string timestamp = DateTime.Now.ToString("HH:mm:ss");
                txtLog.AppendText($"[{timestamp}] {message}{Environment.NewLine}");
                txtLog.ScrollToEnd();
            });
        }

        private void btnClearLog_Click(object sender, RoutedEventArgs e)
        {
            txtLog.Clear();
        }

        private static bool IsVideoFile(string path)
        {
            string ext = Path.GetExtension(path);
            var valid = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".mp4", ".mkv", ".mov", ".avi", ".webm", ".flv", ".ts", ".m4v", ".wmv", ".3gp"
            };
            return valid.Contains(ext);
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_isSingleCompressing || _queueService.IsRunning)
            {
                var choice = MessageBox.Show(
                    this, 
                    "A video compression job is currently running in background!\nAre you sure you want to stop and exit?", 
                    "Exit Confirmation", 
                    MessageBoxButton.YesNo, 
                    MessageBoxImage.Warning);

                if (choice == MessageBoxResult.No)
                {
                    e.Cancel = true;
                    return;
                }

                _singleCts?.Cancel();
                _queueService.StopQueue();
            }
        }

        #endregion
    }
}
