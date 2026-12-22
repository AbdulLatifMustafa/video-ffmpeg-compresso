using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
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
        private readonly ISettingsService _settingsService;
        private readonly IFFmpegService _ffmpegService;
        private readonly IQueueManagerService _queueService;
        private readonly ILocalizationService _locService;
        private readonly IThemeService _themeService;

        private const int MaxLogChars = 25000;
        private const int LogFlushBatchLimit = 120;

        private VideoInfo? _currentVideoInfo;
        private CancellationTokenSource? _singleCts;
        private CancellationTokenSource? _probeCts;
        private bool _isSingleCompressing = false;
        private string _lastSuccessfulOutputFile = string.Empty;
        private string _lastProbedPath = string.Empty;
        private CompressionResult? _lastResult;
        private bool _suppressPreviewUpdate = false;
        private RadioButton? _lastActiveNav;

        private readonly ObservableCollection<QueueItem> _queueItems = new();
        private readonly ConcurrentQueue<string> _pendingLogs = new();
        private readonly DispatcherTimer _uiFlushTimer;
        private readonly StringBuilder _logBuilder = new(2048);
        private bool _queueSummaryDirty;
        private long _lastSingleProgressTick;

        public MainWindow()
        {
            InitializeComponent();

            _locService = LocalizationService.Instance;
            _themeService = ThemeService.Instance;
            _dbService = DatabaseService.Instance;
            _settingsService = new SettingsService(_dbService);
            _ffmpegService = new FFmpegService();
            _queueService = new QueueManagerService(_dbService, _ffmpegService);

            _themeService.ApplyWindowChrome(this);

            // Bind Queue DataGrid once to ObservableCollection (rows update in-place via INotifyPropertyChanged)
            dgvQueue.ItemsSource = _queueItems;

            // Lightweight UI flush timer to batch console logs & summary counts without freezing the UI thread
            _uiFlushTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(150)
            };
            _uiFlushTimer.Tick += UiFlushTimer_Tick;
            _uiFlushTimer.Start();

            // Hook Queue events
            _queueService.ItemStatusChanged += OnQueueItemStatusChanged;
            _queueService.ItemProgressUpdated += OnQueueItemProgressUpdated;
            _queueService.QueueStarted += OnQueueStarted;
            _queueService.QueueCompleted += OnQueueCompleted;
            _queueService.LogMessage += OnQueueLogMessage;

            _settingsService.SettingsSaved += OnSettingsSaved;
            _locService.LanguageChanged += OnLanguageChanged;
            _themeService.ThemeChanged += OnThemeChanged;

            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Apply language from settings
            var langStr = _settingsService.CurrentSettings.Language;
            bool isArabic = string.Equals(langStr, "Arabic", StringComparison.OrdinalIgnoreCase) || langStr == "العربية";
            _locService.SetLanguage(isArabic ? AppLanguage.Arabic : AppLanguage.English);

            UpdateThemeButtonLabel();
            UpdateLocalizedHeaders();
            PopulateDropdowns();
            ApplySettingsToUi();
            UpdateMetadataChips();

            _lastActiveNav = navBtnSingle;
            navBtnSingle.IsChecked = true;

            await InitializeFFmpegAsync();
            LoadQueueFromDatabase();
            RefreshHistoryGrid();
            UpdateCommandPreview();
        }

        private void OnLanguageChanged()
        {
            Dispatcher.Invoke(() =>
            {
                UpdateThemeButtonLabel();
                UpdateSectionTitle();
                UpdateLocalizedHeaders();
                PopulateDropdowns(preserveSelection: true);
                UpdateMetadataChips();
                RefreshQueueGrid();
                RefreshHistoryGrid();
                UpdateCapabilitiesLabels();

                if (_queueService.IsPaused)
                    lblPauseQueue.Text = _locService.Get("Resume");
                else
                    lblPauseQueue.Text = _locService.Get("Pause");

                if (_lastResult != null && borderResults.Visibility == Visibility.Visible)
                {
                    lblResultStats.Text = string.Format(
                        _locService.Get("ResultStatsFormat"),
                        FileSizeHelper.FormatBytes(_lastResult.InputSizeBytes),
                        FileSizeHelper.FormatBytes(_lastResult.OutputSizeBytes),
                        FileSizeHelper.FormatBytes(_lastResult.SavedBytes),
                        _lastResult.ReductionPercentage);
                }

                if (_ffmpegService.IsConfigured)
                {
                    lblFfmpegStatus.Text = $"{_locService.Get("FfmpegReady")} ({_ffmpegService.Capabilities.FFmpegVersion})";
                }
                else
                {
                    lblFfmpegStatus.Text = _locService.Get("FfmpegNotFound");
                }

                if (!_isSingleCompressing && _lastResult == null)
                {
                    lblProgressMetrics.Text = _locService.Get("ReadyToCompress");
                }
            });
        }

        private void OnThemeChanged()
        {
            Dispatcher.Invoke(() =>
            {
                UpdateThemeButtonLabel();
                UpdateFfmpegStatusDot();
            });
        }

        private void UpdateThemeButtonLabel()
        {
            if (lblThemeButtonText == null) return;
            lblThemeButtonText.Text = _themeService.CurrentMode switch
            {
                AppThemeMode.Dark => _locService.Get("ThemeDark"),
                AppThemeMode.Light => _locService.Get("ThemeLight"),
                _ => _locService.Get("ThemeSystem")
            };
        }

        private void UpdateLocalizedHeaders()
        {
            if (colQId == null) return;

            colQId.Header = _locService.Get("ColId");
            colQFileName.Header = _locService.Get("FileName");
            colQInputSize.Header = _locService.Get("InputSize");
            colQSettings.Header = _locService.Get("Summary");
            colQStatus.Header = _locService.Get("Status");
            colQProgress.Header = _locService.Get("Progress");
            colQSpeed.Header = _locService.Get("Speed");
            colQOutput.Header = _locService.Get("OutputPath");

            colHDate.Header = _locService.Get("Date");
            colHFileName.Header = _locService.Get("FileName");
            colHInputSize.Header = _locService.Get("InputSize");
            colHOutputSize.Header = _locService.Get("OutputSize");
            colHSaved.Header = _locService.Get("SavedSize");
            colHReduction.Header = _locService.Get("Reduction");
            colHDuration.Header = _locService.Get("Duration");
            colHStatus.Header = _locService.Get("Status");
            colHSettings.Header = _locService.Get("Summary");
        }

        private void PopulateDropdowns(bool preserveSelection = false)
        {
            string? prevVideoCodec = preserveSelection ? GetComboValue(cmbVideoCodec) : null;
            string? prevHw = preserveSelection ? GetComboValue(cmbHwAccel) : null;
            string? prevPreset = preserveSelection ? GetComboValue(cmbPreset) : null;
            string? prevTune = preserveSelection ? GetComboValue(cmbTune) : null;
            string? prevPixFmt = preserveSelection ? GetComboValue(cmbPixFmt) : null;
            string? prevRes = preserveSelection ? GetComboValue(cmbResolution) : null;
            string? prevScale = preserveSelection ? GetComboValue(cmbScaleMode) : null;
            string? prevFps = preserveSelection ? GetComboValue(cmbFps) : null;
            string? prevAudioCodec = preserveSelection ? GetComboValue(cmbAudioCodec) : null;
            string? prevAudioBr = preserveSelection ? GetComboValue(cmbAudioBitrate) : null;
            string? prevSampleRate = preserveSelection ? GetComboValue(cmbAudioSampleRate) : null;
            string? prevContainer = preserveSelection ? GetComboValue(cmbContainer) : null;

            _suppressPreviewUpdate = true;

            cmbVideoCodec.ItemsSource = BuildVideoCodecOptions(null);

            cmbHwAccel.ItemsSource = new[]
            {
                new ComboOption("CPU", _locService.Get("OptHwCpu")),
                new ComboOption("NVIDIA NVENC", "NVIDIA (NVENC)"),
                new ComboOption("Intel QSV", "Intel (QSV)"),
                new ComboOption("AMD AMF", "AMD (AMF)"),
                new ComboOption("Auto", _locService.Get("OptHwAuto"))
            };

            cmbPreset.ItemsSource = new[]
            {
                new ComboOption("ultrafast", _locService.Get("OptSpeedUltraFast")),
                new ComboOption("superfast", _locService.Get("OptSpeedSuperFast")),
                new ComboOption("veryfast", _locService.Get("OptSpeedVeryFast")),
                new ComboOption("faster", _locService.Get("OptSpeedFaster")),
                new ComboOption("fast", _locService.Get("OptSpeedFast")),
                new ComboOption("medium", _locService.Get("OptSpeedMedium")),
                new ComboOption("slow", _locService.Get("OptSpeedSlow")),
                new ComboOption("slower", _locService.Get("OptSpeedSlower")),
                new ComboOption("veryslow", _locService.Get("OptSpeedVerySlow")),
                new ComboOption("placebo", _locService.Get("OptSpeedPlacebo"))
            };

            cmbTune.ItemsSource = new[]
            {
                new ComboOption("None", _locService.Get("OptNone")),
                new ComboOption("film", _locService.Get("OptTuneFilm")),
                new ComboOption("animation", _locService.Get("OptTuneAnim")),
                new ComboOption("grain", _locService.Get("OptTuneGrain")),
                new ComboOption("stillimage", _locService.Get("OptTuneStill")),
                new ComboOption("fastdecode", _locService.Get("OptTuneFastDecode")),
                new ComboOption("zerolatency", _locService.Get("OptTuneZeroLatency"))
            };

            cmbPixFmt.ItemsSource = new[]
            {
                new ComboOption("yuv420p", "yuv420p (" + _locService.Get("OptNone") + ")"),
                new ComboOption("yuv422p", "yuv422p"),
                new ComboOption("yuv444p", "yuv444p"),
                new ComboOption("yuv420p10le", "yuv420p10le (10-bit)"),
                new ComboOption("Auto", _locService.Get("OptHwAuto"))
            };

            cmbResolution.ItemsSource = new[]
            {
                new ComboOption("Original", _locService.Get("OptOriginal")),
                new ComboOption("1080x1920", _locService.Get("OptRes1080pShort")),
                new ComboOption("720x1280", _locService.Get("OptRes720pShort")),
                new ComboOption("2160x3840", _locService.Get("OptRes4kShort")),
                new ComboOption("1920x1080", _locService.Get("OptRes1080p")),
                new ComboOption("1280x720", _locService.Get("OptRes720p")),
                new ComboOption("2560x1440", _locService.Get("OptRes1440p")),
                new ComboOption("3840x2160", _locService.Get("OptRes4k")),
                new ComboOption("854x480", _locService.Get("OptRes480p")),
                new ComboOption("640x360", _locService.Get("OptRes360p")),
                new ComboOption("1080x1080", _locService.Get("OptRes1080Sq")),
                new ComboOption("720x720", _locService.Get("OptRes720Sq"))
            };

            cmbScaleMode.ItemsSource = new[]
            {
                new ComboOption("Full Screen (Crop to Fill)", _locService.Get("OptScaleCrop")),
                new ComboOption("Full Screen - Left Focus", _locService.Get("OptScaleLeft")),
                new ComboOption("Full Screen - Right Focus", _locService.Get("OptScaleRight")),
                new ComboOption("Blurred Background", _locService.Get("OptScaleBlur")),
                new ComboOption("Fit (Letterbox/Pillarbox)", _locService.Get("OptScaleFit")),
                new ComboOption("Stretch", _locService.Get("OptScaleStretch"))
            };

            cmbFps.ItemsSource = new[]
            {
                new ComboOption("Original", _locService.Get("OptOriginal")),
                new ComboOption("24", "24"),
                new ComboOption("25", "25"),
                new ComboOption("30", "30"),
                new ComboOption("50", "50"),
                new ComboOption("60", "60")
            };

            cmbAudioCodec.ItemsSource = new[]
            {
                new ComboOption("AAC", "AAC (" + _locService.Get("OptNone") + ")"),
                new ComboOption("MP3", "MP3"),
                new ComboOption("Opus", "Opus"),
                new ComboOption("Vorbis", "Vorbis"),
                new ComboOption("Copy", _locService.Get("OptAudioCopy")),
                new ComboOption("Disable Audio", _locService.Get("OptAudioDisable"))
            };

            cmbAudioBitrate.ItemsSource = new[]
            {
                new ComboOption("64k", _locService.Get("OptAudioBr64")),
                new ComboOption("96k", _locService.Get("OptAudioBr96")),
                new ComboOption("128k", _locService.Get("OptAudioBr128")),
                new ComboOption("160k", _locService.Get("OptAudioBr160")),
                new ComboOption("192k", _locService.Get("OptAudioBr192")),
                new ComboOption("256k", _locService.Get("OptAudioBr256")),
                new ComboOption("320k", _locService.Get("OptAudioBr320"))
            };

            cmbAudioSampleRate.ItemsSource = new[]
            {
                new ComboOption("Original", _locService.Get("OptOriginal")),
                new ComboOption("44100", "44100 Hz"),
                new ComboOption("48000", "48000 Hz"),
                new ComboOption("96000", "96000 Hz")
            };

            cmbContainer.ItemsSource = new[]
            {
                new ComboOption("MP4", "MP4"),
                new ComboOption("MKV", "MKV"),
                new ComboOption("WebM", "WebM"),
                new ComboOption("MOV", "MOV"),
                new ComboOption("AVI", "AVI")
            };

            if (preserveSelection)
            {
                SetComboValue(cmbVideoCodec, prevVideoCodec, "libx264");
                SetComboValue(cmbHwAccel, prevHw, "CPU");
                SetComboValue(cmbPreset, prevPreset, "slow");
                SetComboValue(cmbTune, prevTune, "None");
                SetComboValue(cmbPixFmt, prevPixFmt, "yuv420p");
                SetComboValue(cmbResolution, prevRes, "Original");
                SetComboValue(cmbScaleMode, prevScale, "Fit (Letterbox/Pillarbox)");
                SetComboValue(cmbFps, prevFps, "Original");
                SetComboValue(cmbAudioCodec, prevAudioCodec, "AAC");
                SetComboValue(cmbAudioBitrate, prevAudioBr, "160k");
                SetComboValue(cmbAudioSampleRate, prevSampleRate, "Original");
                SetComboValue(cmbContainer, prevContainer, "MP4");
            }

            _suppressPreviewUpdate = false;
        }

        private List<ComboOption> BuildVideoCodecOptions(FFmpegCapabilities? caps)
        {
            var options = new List<ComboOption>
            {
                new("libx264", _locService.Get("OptCodecH264")),
                new("libx265", _locService.Get("OptCodecH265")),
                new("libvpx-vp9", _locService.Get("OptCodecVp9")),
                new("libaom-av1", _locService.Get("OptCodecAv1")),
                new("mpeg4", _locService.Get("OptCodecMpeg4"))
            };

            if (caps != null)
            {
                if (caps.HasNvencH264) options.Add(new("h264_nvenc", "NVIDIA H.264 (NVENC)"));
                if (caps.HasNvencHevc) options.Add(new("hevc_nvenc", "NVIDIA H.265 (NVENC)"));
                if (caps.HasNvencAv1) options.Add(new("av1_nvenc", "NVIDIA AV1 (NVENC)"));
                if (caps.HasQsvH264) options.Add(new("h264_qsv", "Intel H.264 (QSV)"));
                if (caps.HasQsvHevc) options.Add(new("hevc_qsv", "Intel H.265 (QSV)"));
                if (caps.HasAmfH264) options.Add(new("h264_amf", "AMD H.264 (AMF)"));
                if (caps.HasAmfHevc) options.Add(new("hevc_amf", "AMD H.265 (AMF)"));
            }

            return options;
        }

        private static string GetComboValue(ComboBox? cb)
        {
            if (cb?.SelectedItem is ComboOption opt) return opt.Value;
            return cb?.SelectedItem?.ToString() ?? string.Empty;
        }

        private static void SetComboValue(ComboBox cb, string? value, string defaultValue)
        {
            if (cb == null) return;
            string val = string.IsNullOrWhiteSpace(value) ? defaultValue : value;

            foreach (var item in cb.Items)
            {
                string itemVal = item is ComboOption opt ? opt.Value : (item?.ToString() ?? string.Empty);
                if (itemVal.Equals(val, StringComparison.OrdinalIgnoreCase) ||
                    itemVal.StartsWith(val, StringComparison.OrdinalIgnoreCase) ||
                    val.StartsWith(itemVal, StringComparison.OrdinalIgnoreCase))
                {
                    cb.SelectedItem = item;
                    return;
                }
            }

            if (cb.SelectedIndex < 0 && cb.Items.Count > 0) cb.SelectedIndex = 0;
        }

        #region Navigation

        private void navBtn_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded || navBtnSingle == null || viewSingle == null || viewQueue == null || viewHistory == null || viewCaps == null || lblSectionTitle == null) return;

            if (navBtnSingle.IsChecked == true)
            {
                _lastActiveNav = navBtnSingle;
                ShowView(viewSingle, "SectionSingle");
            }
            else if (navBtnQueue.IsChecked == true)
            {
                _lastActiveNav = navBtnQueue;
                ShowView(viewQueue, "SectionQueue");
                RefreshQueueGrid();
            }
            else if (navBtnHistory.IsChecked == true)
            {
                _lastActiveNav = navBtnHistory;
                ShowView(viewHistory, "SectionHistory");
                RefreshHistoryGrid();
            }
            else if (navBtnCaps.IsChecked == true)
            {
                _lastActiveNav = navBtnCaps;
                ShowView(viewCaps, "SectionCaps");
                UpdateCapabilitiesLabels();
            }
            else if (navBtnSettings.IsChecked == true)
            {
                OpenSettingsDialog();
                (_lastActiveNav ?? navBtnSingle).IsChecked = true;
            }
        }

        private void OpenSettingsDialog()
        {
            var dlg = new SettingsWindow(_settingsService, _ffmpegService, _dbService)
            {
                Owner = this
            };

            if (dlg.ShowDialog() == true)
            {
                ApplySettingsToUi();
                UpdateThemeButtonLabel();
                _hasShownMissingDialog = false;
                InitializeFFmpegAsync(showDialogOnFailure: true).ConfigureAwait(false);
            }
        }

        private void ShowView(UIElement target, string titleKey)
        {
            viewSingle.Visibility = ReferenceEquals(target, viewSingle) ? Visibility.Visible : Visibility.Collapsed;
            viewQueue.Visibility = ReferenceEquals(target, viewQueue) ? Visibility.Visible : Visibility.Collapsed;
            viewHistory.Visibility = ReferenceEquals(target, viewHistory) ? Visibility.Visible : Visibility.Collapsed;
            viewCaps.Visibility = ReferenceEquals(target, viewCaps) ? Visibility.Visible : Visibility.Collapsed;
            lblSectionTitle.Text = _locService.Get(titleKey);
        }

        private void UpdateSectionTitle()
        {
            if (navBtnQueue.IsChecked == true)
                lblSectionTitle.Text = _locService.Get("SectionQueue");
            else if (navBtnHistory.IsChecked == true)
                lblSectionTitle.Text = _locService.Get("SectionHistory");
            else if (navBtnCaps.IsChecked == true)
                lblSectionTitle.Text = _locService.Get("SectionCaps");
            else
                lblSectionTitle.Text = _locService.Get("SectionSingle");
        }

        #endregion

        #region Theme, Language & Header

        private void btnThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            var nextMode = _themeService.CurrentMode switch
            {
                AppThemeMode.System => AppThemeMode.Light,
                AppThemeMode.Light => AppThemeMode.Dark,
                _ => AppThemeMode.System
            };

            _themeService.ApplyTheme(nextMode);

            var s = _settingsService.CurrentSettings;
            s.Theme = nextMode.ToString();
            _settingsService.SaveSettings(s);
        }

        private void btnLanguageToggle_Click(object sender, RoutedEventArgs e)
        {
            var nextLang = _locService.CurrentLanguage == AppLanguage.Arabic
                ? AppLanguage.English
                : AppLanguage.Arabic;

            _locService.SetLanguage(nextLang);

            var s = _settingsService.CurrentSettings;
            s.Language = nextLang.ToString();
            _settingsService.SaveSettings(s);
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
                MessageBox.Show(this, _locService.Get("DlgFolderMissingMsg"), _locService.Get("DlgFolderMissingTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        #endregion

        #region FFmpeg Detection & Initialization

        private bool _hasShownMissingDialog = false;

        private async Task InitializeFFmpegAsync(bool showDialogOnFailure = true)
        {
            lblFfmpegStatus.Text = _locService.Get("FfmpegDetecting");
            dotFfmpegStatus.Fill = (Brush)FindResource("BrushWarning");

            var settings = _settingsService.CurrentSettings;
            bool ready = await _ffmpegService.InitializeAsync(settings.FFmpegPath, settings.FFprobePath);

            if (ready)
            {
                _hasShownMissingDialog = false;
                lblFfmpegStatus.Text = $"{_locService.Get("FfmpegReady")} ({_ffmpegService.Capabilities.FFmpegVersion})";
                dotFfmpegStatus.Fill = (Brush)FindResource("BrushSuccess");
                btnStart.IsEnabled = true;

                PopulateDynamicCapabilities();
            }
            else
            {
                lblFfmpegStatus.Text = _locService.Get("FfmpegNotFound");
                dotFfmpegStatus.Fill = (Brush)FindResource("BrushDanger");
                btnStart.IsEnabled = false;

                UpdateCapabilitiesLabels();

                if (_ffmpegService.MissingDependencies.Count > 0)
                {
                    AppendLog($"[ERROR] Missing engine files: {string.Join(", ", _ffmpegService.MissingDependencies)}");

                    if (showDialogOnFailure && !_hasShownMissingDialog && IsLoaded)
                    {
                        _hasShownMissingDialog = true;
                        var dlg = new MissingFilesDialog(_ffmpegService.FFmpegPath, _ffmpegService.MissingDependencies)
                        {
                            Owner = this
                        };
                        dlg.ShowDialog();

                        if (dlg.OpenSettingsRequested)
                        {
                            OpenSettingsDialog();
                        }
                    }
                }
                else
                {
                    AppendLog("[WARN] FFmpeg was not detected automatically. Open Settings to configure ffmpeg.exe.");
                }
            }
        }

        private void UpdateFfmpegStatusDot()
        {
            if (dotFfmpegStatus == null) return;
            dotFfmpegStatus.Fill = (Brush)FindResource(_ffmpegService.IsConfigured ? "BrushSuccess" : "BrushDanger");
        }

        private void PopulateDynamicCapabilities()
        {
            var caps = _ffmpegService.Capabilities;

            _suppressPreviewUpdate = true;

            string prevCodec = GetComboValue(cmbVideoCodec);
            if (string.IsNullOrWhiteSpace(prevCodec))
                prevCodec = _settingsService.CurrentSettings.DefaultVideoCodec;

            var videoCodecs = BuildVideoCodecOptions(caps);
            cmbVideoCodec.ItemsSource = videoCodecs;
            SetComboValue(cmbVideoCodec, prevCodec, "libx264");

            UpdateCapabilitiesLabels();

            txtCapsVideo.Text = string.Join(Environment.NewLine, caps.VideoEncoders.OrderBy(x => x));
            txtCapsAudio.Text = string.Join(Environment.NewLine, caps.AudioEncoders.OrderBy(x => x));
            txtCapsHw.Text = caps.HardwareAccelerators.Count > 0
                ? string.Join(Environment.NewLine, caps.HardwareAccelerators.OrderBy(x => x))
                : _locService.Get("NoHwAccels");

            _suppressPreviewUpdate = false;
        }

        private void UpdateCapabilitiesLabels()
        {
            if (lblCapsFfmpegPath == null) return;
            var caps = _ffmpegService.Capabilities;
            lblCapsFfmpegPath.Text = $"FFmpeg: {_ffmpegService.FFmpegPath}  |  FFprobe: {_ffmpegService.FFprobePath}";
            lblCapsVersion.Text = $"{_locService.Get("VersionLabel")}: {caps.FFmpegVersion}";
            lblCapsDb.Text = $"{_locService.Get("DatabaseLabel")}: {_dbService.DatabasePath}";
            lblCapsLogs.Text = $"{_locService.Get("LogsFolderLabel")}: {LoggerService.Instance.LogsDirectory}";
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

            SetComboValue(cmbVideoCodec, s.DefaultVideoCodec, "libx264");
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

        #endregion

        #region Drag & Drop & Input Probing

        private void Window_DragEnter(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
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
                        if (MediaFileHelper.IsVideoFile(file))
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
                Title = _locService.Get("DlgSelectVideoTitle"),
                Filter = MediaFileHelper.VideoFileFilter,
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
            UpdateCommandPreview();

            _probeCts?.Cancel();
            _probeCts?.Dispose();
            _probeCts = null;

            if (!File.Exists(path))
            {
                _lastProbedPath = string.Empty;
                ClearMetadataDisplay();
                return;
            }

            if (string.Equals(path, _lastProbedPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var cts = new CancellationTokenSource();
            _probeCts = cts;

            try
            {
                // Debounce rapid typing/pasting so ffprobe is not launched repeatedly
                await Task.Delay(250, cts.Token);
                if (cts.IsCancellationRequested) return;

                SuggestOutputNames(path);
                await AnalyzeInputVideoAsync(path, cts.Token);
            }
            catch (OperationCanceledException)
            {
                // Superseded by newer input path
            }
        }

        private async void btnProbe_Click(object sender, RoutedEventArgs e)
        {
            string path = txtInputPath.Text.Trim();
            if (File.Exists(path))
            {
                _lastProbedPath = string.Empty;
                await AnalyzeInputVideoAsync(path);
            }
            else
            {
                MessageBox.Show(this, _locService.Get("DlgNoFileMsg"), _locService.Get("DlgNoFileTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async Task AnalyzeInputVideoAsync(string filePath, CancellationToken cancellationToken = default)
        {
            if (!_ffmpegService.IsConfigured || string.IsNullOrWhiteSpace(_ffmpegService.FFprobePath))
            {
                chipSize.Text = $"{_locService.Get("MetaSize")}: {FileSizeHelper.FormatBytes(new FileInfo(filePath).Length)}";
                return;
            }

            chipSize.Text = _locService.Get("Analyzing");

            try
            {
                var ffprobe = new FFprobeService(_ffmpegService.FFprobePath);
                var info = await ffprobe.GetVideoInfoAsync(filePath, cancellationToken);
                if (cancellationToken.IsCancellationRequested) return;

                _currentVideoInfo = info;
                _lastProbedPath = filePath;
                UpdateMetadataChips();
            }
            catch (OperationCanceledException)
            {
                // Probe cancelled
            }
            catch (Exception ex)
            {
                chipSize.Text = _locService.Get("AnalyzeError");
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
                chipFps.Text = $"{_locService.Get("MetaFps")}: {_currentVideoInfo.FormattedFps}";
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
            chipSize.Text = $"{_locService.Get("MetaSize")}: -";
            chipRes.Text = $"{_locService.Get("MetaRes")}: -";
            chipDuration.Text = $"{_locService.Get("MetaDuration")}: -";
            chipFps.Text = $"{_locService.Get("MetaFps")}: -";
            chipVideo.Text = $"{_locService.Get("MetaVideo")}: -";
            chipAudio.Text = $"{_locService.Get("MetaAudio")}: -";
        }

        private void SuggestOutputNames(string inputPath)
        {
            string dir = Path.GetDirectoryName(inputPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (string.IsNullOrWhiteSpace(txtOutputFolder.Text))
            {
                txtOutputFolder.Text = dir;
            }

            string baseName = Path.GetFileNameWithoutExtension(inputPath);
            string container = GetComboValue(cmbContainer).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(container)) container = "mp4";
            txtOutputFileName.Text = $"{baseName}_compressed.{container}";
        }

        #endregion

        #region Setting Changed Handlers & Presets

        private void OnSettingChanged(object sender, RoutedEventArgs e) => UpdateCommandPreview();
        private void OnSettingChanged(object sender, SelectionChangedEventArgs e) => UpdateCommandPreview();
        private void OnSettingChanged(object sender, TextChangedEventArgs e) => UpdateCommandPreview();
        private void sliderCrf_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateCommandPreview();

        private void cmbHwAccel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string hw = GetComboValue(cmbHwAccel);
            if (hw == "NVIDIA NVENC")
            {
                SetComboValue(cmbPreset, "medium", "medium");
            }
            UpdateCommandPreview();
        }

        private void cmbResolution_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateCommandPreview();
        private void cmbFps_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateCommandPreview();

        private void cmbAudioCodec_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string ac = GetComboValue(cmbAudioCodec);
            bool isCopyOrDisabled = ac == "Copy" || ac == "Disable Audio";
            if (cmbAudioBitrate != null) cmbAudioBitrate.IsEnabled = !isCopyOrDisabled;
            if (cmbAudioSampleRate != null) cmbAudioSampleRate.IsEnabled = !isCopyOrDisabled;
            UpdateCommandPreview();
        }

        private void cmbContainer_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string container = GetComboValue(cmbContainer).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(container)) container = "mp4";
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
                Title = _locService.Get("DlgSelectFolderTitle"),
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

        private void ApplyPreset(CompressionPreset preset)
        {
            _suppressPreviewUpdate = true;
            SetComboValue(cmbVideoCodec, preset.VideoCodec, preset.VideoCodec);
            SetComboValue(cmbHwAccel, preset.HwAccel, preset.HwAccel);
            sliderCrf.Value = preset.Crf;
            SetComboValue(cmbPreset, preset.SpeedPreset, preset.SpeedPreset);
            SetComboValue(cmbTune, "None", "None");
            SetComboValue(cmbResolution, preset.Resolution, preset.Resolution);
            SetComboValue(cmbScaleMode, preset.ScaleMode, preset.ScaleMode);
            SetComboValue(cmbFps, "Original", "Original");
            SetComboValue(cmbAudioCodec, preset.AudioCodec, preset.AudioCodec);
            SetComboValue(cmbAudioBitrate, preset.AudioBitrate, preset.AudioBitrate);
            SetComboValue(cmbContainer, preset.ContainerFormat, preset.ContainerFormat);
            chkFastStart.IsChecked = preset.FastStart;
            _suppressPreviewUpdate = false;
            UpdateCommandPreview();
            AppendLog($"[PRESET] Applied '{preset.DisplayLabel}'.");
        }

        private void btnPresetYt_Click(object sender, RoutedEventArgs e) => ApplyPreset(CompressionPreset.YouTube1080p);
        private void btnPresetShorts_Click(object sender, RoutedEventArgs e) => ApplyPreset(CompressionPreset.YouTubeShorts);
        private void btnPresetHq_Click(object sender, RoutedEventArgs e) => ApplyPreset(CompressionPreset.HighQuality);
        private void btnPresetSmall_Click(object sender, RoutedEventArgs e) => ApplyPreset(CompressionPreset.SmallFile);
        private void btnPresetFast_Click(object sender, RoutedEventArgs e) => ApplyPreset(CompressionPreset.FastEncode);
        private void btnPresetInstagram_Click(object sender, RoutedEventArgs e) => ApplyPreset(CompressionPreset.InstagramSquare);

        #endregion

        #region Command Building & Preview

        private CompressionSettings BuildCurrentSettings()
        {
            return new CompressionSettings
            {
                VideoCodec = GetComboValueOrDefault(cmbVideoCodec, "libx264"),
                HwAccel = GetComboValueOrDefault(cmbHwAccel, "CPU"),
                Crf = (int)Math.Round(sliderCrf.Value),
                Preset = GetComboValueOrDefault(cmbPreset, "slow"),
                Tune = GetComboValueOrDefault(cmbTune, "None"),
                PixelFormat = GetComboValueOrDefault(cmbPixFmt, "yuv420p"),
                Resolution = GetComboValueOrDefault(cmbResolution, "Original"),
                ScaleMode = GetComboValueOrDefault(cmbScaleMode, "Fit (Letterbox/Pillarbox)"),
                Fps = GetComboValueOrDefault(cmbFps, "Original"),
                AudioCodec = GetComboValueOrDefault(cmbAudioCodec, "AAC"),
                AudioBitrate = GetComboValueOrDefault(cmbAudioBitrate, "160k"),
                AudioSampleRate = GetComboValueOrDefault(cmbAudioSampleRate, "Original"),
                ContainerFormat = GetComboValueOrDefault(cmbContainer, "MP4"),
                OutputFolder = txtOutputFolder.Text.Trim(),
                OutputFileName = txtOutputFileName.Text.Trim(),
                AdditionalArguments = txtAdditionalArgs.Text.Trim(),
                EnableFastStart = chkFastStart.IsChecked == true
            };
        }

        private static string GetComboValueOrDefault(ComboBox? cb, string fallback)
        {
            string val = GetComboValue(cb);
            return string.IsNullOrWhiteSpace(val) ? fallback : val;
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
                MessageBox.Show(this, _locService.Get("DlgCopiedMsg"), _locService.Get("DlgCopiedTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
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
                MessageBox.Show(this, _locService.Get("DlgNoFileMsg"), _locService.Get("DlgNoFileTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!_ffmpegService.IsConfigured)
            {
                MessageBox.Show(this, _locService.Get("DlgFfmpegMissingMsg"), _locService.Get("DlgFfmpegMissingTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var settings = BuildCurrentSettings();
            string outputPath = settings.GetFullOutputPath();

            if (string.IsNullOrWhiteSpace(outputPath))
            {
                MessageBox.Show(this, _locService.Get("DlgOutputReqMsg"), _locService.Get("DlgOutputReqTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.Equals(Path.GetFullPath(inputPath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, _locService.Get("DlgPathConflictMsg"), _locService.Get("DlgPathConflictTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_currentVideoInfo == null)
            {
                await AnalyzeInputVideoAsync(inputPath);
            }

            _isSingleCompressing = true;
            _lastResult = null;
            btnStart.IsEnabled = false;
            btnCancel.IsEnabled = true;
            btnAddToQueue.IsEnabled = false;
            borderResults.Visibility = Visibility.Collapsed;
            progressBar.Value = 0;
            lblProgressPercentage.Text = "0.0%";
            lblProgressMetrics.Text = _locService.Get("StartingCompression");

            _lastSingleProgressTick = 0;
            _singleCts = new CancellationTokenSource();
            var compressor = new CompressionService(_ffmpegService.FFmpegPath);

            compressor.ProgressUpdated += (prog) =>
            {
                long now = Environment.TickCount64;
                if (prog.Percentage < 99.9 && now - _lastSingleProgressTick < 120)
                {
                    return;
                }
                _lastSingleProgressTick = now;

                double pct = Math.Max(0, Math.Min(100, prog.Percentage));
                string summary = prog.StatusSummary;

                Dispatcher.BeginInvoke(() =>
                {
                    progressBar.Value = pct;
                    lblProgressPercentage.Text = $"{pct:0.0}%";
                    lblProgressMetrics.Text = summary;
                });
            };

            compressor.LogReceived += AppendLog;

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
                    _lastResult = result;
                    progressBar.Value = 100;
                    lblProgressPercentage.Text = "100%";
                    lblProgressMetrics.Text = string.Format(_locService.Get("FinishedIn"), result.Duration.ToString(@"mm\:ss"));

                    borderResults.Visibility = Visibility.Visible;
                    lblResultStats.Text = string.Format(
                        _locService.Get("ResultStatsFormat"),
                        FileSizeHelper.FormatBytes(result.InputSizeBytes),
                        FileSizeHelper.FormatBytes(result.OutputSizeBytes),
                        FileSizeHelper.FormatBytes(result.SavedBytes),
                        result.ReductionPercentage);

                    string summary = $"{settings.VideoCodec}, CRF {settings.Crf}, {settings.Preset}, {settings.AudioCodec}";
                    _dbService.AddHistory(result, summary);
                    RefreshHistoryGrid();
                }
                else if (result.Cancelled)
                {
                    lblProgressMetrics.Text = _locService.Get("CompressionCancelled");
                    AppendLog("[INFO] Operation cancelled by user.");
                }
                else
                {
                    lblProgressMetrics.Text = _locService.Get("CompressionFailed");
                    MessageBox.Show(this, result.ErrorMessage, _locService.Get("DlgFfmpegErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                lblProgressMetrics.Text = _locService.Get("CompressionFailed");
                MessageBox.Show(this, $"{_locService.Get("DlgUnexpectedError")}\n{ex.Message}", _locService.Get("DlgErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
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
                lblProgressMetrics.Text = _locService.Get("Cancelling");
                _singleCts.Cancel();
            }
        }

        private void btnAddToQueue_Click(object sender, RoutedEventArgs e)
        {
            string inputPath = txtInputPath.Text.Trim();
            if (string.IsNullOrWhiteSpace(inputPath) || !File.Exists(inputPath))
            {
                MessageBox.Show(this, _locService.Get("DlgNoFileMsg"), _locService.Get("DlgNoFileTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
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
                    MessageBox.Show(this, ex.Message, _locService.Get("DlgErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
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
            var latest = _queueService.Items;

            // Sync ObservableCollection in-place instead of resetting ItemsSource (avoids DataGrid rebuilds)
            bool sameStructure = latest.Count == _queueItems.Count &&
                                 latest.Select(x => x.Id).SequenceEqual(_queueItems.Select(x => x.Id));

            if (!sameStructure)
            {
                _queueItems.Clear();
                foreach (var item in latest)
                {
                    item.NotifyLocalizationChanged();
                    _queueItems.Add(item);
                }
            }
            else
            {
                foreach (var item in _queueItems)
                {
                    item.NotifyLocalizationChanged();
                }
            }

            UpdateQueueSummary(latest);
        }

        private void UpdateQueueSummary(IReadOnlyList<QueueItem> items)
        {
            if (lblQueueSummary == null) return;
            int waiting = 0, completed = 0, failed = 0;
            for (int i = 0; i < items.Count; i++)
            {
                switch (items[i].Status)
                {
                    case QueueStatus.Waiting: waiting++; break;
                    case QueueStatus.Completed: completed++; break;
                    case QueueStatus.Failed: failed++; break;
                }
            }
            lblQueueSummary.Text = string.Format(_locService.Get("QueueSummary"), items.Count, waiting, completed, failed);
        }

        private void OnQueueStarted() => Dispatcher.BeginInvoke(() => UpdateQueueButtons(running: true));
        private void OnQueueCompleted() => Dispatcher.BeginInvoke(() => UpdateQueueButtons(running: false));
        private void OnQueueLogMessage(string msg) => AppendLog($"[BATCH] {msg}");

        private void OnQueueItemStatusChanged(QueueItem item)
        {
            _queueSummaryDirty = true;
            Dispatcher.BeginInvoke(() => RefreshQueueGrid());
        }

        private void OnQueueItemProgressUpdated(QueueItem item, CompressionProgress prog)
        {
            // QueueItem raises INotifyPropertyChanged directly on bound properties; just mark summary dirty if needed
            _queueSummaryDirty = true;
        }

        private void btnAddFilesQueue_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = _locService.Get("DlgAddVideosTitle"),
                Filter = MediaFileHelper.VideoFileFilter,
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
                Title = _locService.Get("DlgSelectFolderTitle"),
                CheckFileExists = false,
                FileName = "Select Folder"
            };

            if (ofd.ShowDialog(this) == true)
            {
                string? dir = Path.GetDirectoryName(ofd.FileName);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    var files = Directory.GetFiles(dir, "*.*", SearchOption.TopDirectoryOnly)
                                         .Where(MediaFileHelper.IsVideoFile)
                                         .ToList();

                    if (files.Count == 0)
                    {
                        MessageBox.Show(this, _locService.Get("DlgNoVideosFoundMsg"), _locService.Get("DlgNoVideosFoundTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    var settings = BuildCurrentSettings();
                    foreach (var file in files)
                    {
                        _queueService.AddItem(file, settings);
                    }
                    RefreshQueueGrid();
                    MessageBox.Show(this, string.Format(_locService.Get("DlgAddedMsg"), files.Count), _locService.Get("DlgAddedTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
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
                MessageBox.Show(this, _locService.Get("DlgFfmpegMissingMsg"), _locService.Get("DlgFfmpegMissingTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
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

        private void btnStopQueue_Click(object sender, RoutedEventArgs e) => _queueService.StopQueue();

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
            if (MessageBox.Show(this, _locService.Get("DlgClearQueueMsg"), _locService.Get("DlgClearQueueTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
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
            var records = _dbService.GetHistory(150);
            dgvHistory.ItemsSource = null;
            dgvHistory.ItemsSource = records;

            if (lblHistorySummary != null)
            {
                long totalSaved = records.Sum(r => r.SavedSize);
                lblHistorySummary.Text = string.Format(_locService.Get("HistorySummary"), records.Count, FileSizeHelper.FormatBytes(totalSaved));
            }
        }

        private void btnRefreshHistory_Click(object sender, RoutedEventArgs e) => RefreshHistoryGrid();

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
            if (MessageBox.Show(this, _locService.Get("DlgClearHistoryMsg"), _locService.Get("DlgClearHistoryTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                _dbService.ClearHistory();
                RefreshHistoryGrid();
            }
        }

        #endregion

        #region Capabilities & Logging

        private async void btnReScanCaps_Click(object sender, RoutedEventArgs e)
        {
            _hasShownMissingDialog = false;
            await InitializeFFmpegAsync(showDialogOnFailure: true);
            if (_ffmpegService.IsConfigured)
            {
                MessageBox.Show(this, _locService.Get("DlgRescanDoneMsg"), _locService.Get("DlgRescanDoneTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void OnSettingsSaved(AppSettings settings)
        {
            Dispatcher.Invoke(() =>
            {
                ApplySettingsToUi();
                UpdateThemeButtonLabel();
                UpdateCommandPreview();
            });
        }

        private void AppendLog(string message)
        {
            // Persist errors/warnings to the Logs/ folder as well as UI queue
            if (message.Contains("[ERROR]", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("[EXCEPTION]", StringComparison.OrdinalIgnoreCase))
            {
                LoggerService.Instance.Error(message);
            }
            else if (message.Contains("[WARN]", StringComparison.OrdinalIgnoreCase))
            {
                LoggerService.Instance.Warning(message);
            }

            // Enqueue without blocking background FFmpeg threads; flushed in batches by _uiFlushTimer
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            _pendingLogs.Enqueue($"[{timestamp}] {message}");
        }

        private void UiFlushTimer_Tick(object? sender, EventArgs e)
        {
            if (!_pendingLogs.IsEmpty)
            {
                _logBuilder.Clear();
                int count = 0;
                while (count < LogFlushBatchLimit && _pendingLogs.TryDequeue(out var line))
                {
                    _logBuilder.AppendLine(line);
                    count++;
                }

                if (_logBuilder.Length > 0)
                {
                    if (txtLog.Text.Length > MaxLogChars)
                    {
                        int keepFrom = Math.Max(0, txtLog.Text.Length - (MaxLogChars / 2));
                        txtLog.Text = txtLog.Text.Substring(keepFrom);
                    }

                    txtLog.AppendText(_logBuilder.ToString());
                    txtLog.ScrollToEnd();
                }
            }

            if (_queueSummaryDirty && viewQueue.Visibility == Visibility.Visible)
            {
                _queueSummaryDirty = false;
                UpdateQueueSummary(_queueItems);
            }
        }

        private void btnOpenLogsFolder_Click(object sender, RoutedEventArgs e)
        {
            string logsDir = LoggerService.Instance.LogsDirectory;
            Directory.CreateDirectory(logsDir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{logsDir}\"") { UseShellExecute = true });
        }

        private void btnClearLog_Click(object sender, RoutedEventArgs e)
        {
            while (_pendingLogs.TryDequeue(out _)) { }
            txtLog.Clear();
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_isSingleCompressing || _queueService.IsRunning)
            {
                var choice = MessageBox.Show(
                    this,
                    _locService.Get("DlgExitMsg"),
                    _locService.Get("DlgExitTitle"),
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

            _uiFlushTimer.Stop();
            _probeCts?.Cancel();
            _probeCts?.Dispose();
            _probeCts = null;

            _queueService.ItemStatusChanged -= OnQueueItemStatusChanged;
            _queueService.ItemProgressUpdated -= OnQueueItemProgressUpdated;
            _queueService.QueueStarted -= OnQueueStarted;
            _queueService.QueueCompleted -= OnQueueCompleted;
            _queueService.LogMessage -= OnQueueLogMessage;
            _settingsService.SettingsSaved -= OnSettingsSaved;
            _locService.LanguageChanged -= OnLanguageChanged;
            _themeService.ThemeChanged -= OnThemeChanged;
        }

        #endregion
    }
}
