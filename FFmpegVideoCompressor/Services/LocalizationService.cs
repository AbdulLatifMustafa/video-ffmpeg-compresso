using System;
using System.Collections.Generic;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Services
{
    public enum AppLanguage
    {
        English,
        Arabic
    }

    public class LocalizationService : ObservableObject, ILocalizationService
    {
        private static LocalizationService? _instance;
        private static readonly object _lock = new();

        public static LocalizationService Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        _instance ??= new LocalizationService();
                    }
                }
                return _instance;
            }
        }

        public AppLanguage CurrentLanguage { get; private set; } = AppLanguage.Arabic;

        public event Action? LanguageChanged;

        private readonly Dictionary<string, string> _en = new();
        private readonly Dictionary<string, string> _ar = new();

        public LocalizationService()
        {
            InitializeTranslations();
        }

        public string this[string key] => Get(key);

        public void SetLanguage(AppLanguage language)
        {
            if (CurrentLanguage != language)
            {
                CurrentLanguage = language;
                OnPropertyChanged("Item[]");
                OnPropertyChanged(nameof(CurrentLanguage));
                OnPropertyChanged(nameof(IsArabic));
                OnPropertyChanged(nameof(FlowDirectionString));
                OnPropertyChanged(nameof(WindowTitle));
                LanguageChanged?.Invoke();
            }
        }

        public bool IsArabic => CurrentLanguage == AppLanguage.Arabic;
        public string FlowDirectionString => IsArabic ? "RightToLeft" : "LeftToRight";
        public string WindowTitle => Get("AppWindowTitle");

        public string Get(string key, string fallback = "")
        {
            var dict = CurrentLanguage == AppLanguage.Arabic ? _ar : _en;
            if (dict.TryGetValue(key, out var val))
            {
                return val;
            }
            if (_en.TryGetValue(key, out var enVal))
            {
                return enVal;
            }
            return string.IsNullOrEmpty(fallback) ? key : fallback;
        }

        private void InitializeTranslations()
        {
            // English (Simple, friendly wording for everyday users)
            _en["AppTitle"] = "Video Compressor";
            _en["AppWindowTitle"] = "Video Compressor";
            _en["AppSubtitle"] = "Simple & Fast Video Tool";
            _en["NavSingle"] = "Compress Video";
            _en["NavQueue"] = "Video Queue";
            _en["NavHistory"] = "Past Jobs";
            _en["NavCaps"] = "System Info";
            _en["NavSettings"] = "Settings";
            _en["SidebarFooter"] = "v2.1  •  Windows";

            _en["SectionSingle"] = "Compress a Video";
            _en["SectionQueue"] = "Video Queue (Batch)";
            _en["SectionHistory"] = "Past Compressions";
            _en["SectionCaps"] = "System & Engine Info";

            _en["FfmpegReady"] = "Engine Ready";
            _en["FfmpegNotFound"] = "Engine Missing";
            _en["FfmpegDetecting"] = "Checking...";
            _en["OutputDir"] = "Save Folder";
            _en["OpenLogsFolder"] = "Open Logs";
            _en["LogsFolderLabel"] = "Logs Folder";
            _en["ThemeSystem"] = "System";
            _en["ThemeDark"] = "Dark";
            _en["ThemeLight"] = "Light";
            _en["ThemeSystemDesc"] = "Follow Windows Theme";
            _en["ThemeDarkDesc"] = "Windows Dark Mode";
            _en["ThemeLightDesc"] = "Windows Light Mode";
            _en["LangToggleLabel"] = "العربية";

            _en["InputGroup"] = "Choose Video";
            _en["VideoFile"] = "Video File";
            _en["Browse"] = "Browse";
            _en["Analyze"] = "Inspect";
            _en["Analyzing"] = "Reading info...";
            _en["AnalyzeError"] = "Could not read info";
            _en["DragDropHint"] = "Drag a video file here or click Browse";
            _en["MetaSize"] = "File Size";
            _en["MetaRes"] = "Resolution";
            _en["MetaDuration"] = "Length";
            _en["MetaFps"] = "Frame Rate";
            _en["MetaVideo"] = "Video Format";
            _en["MetaAudio"] = "Audio";

            _en["VideoSettings"] = "Video Settings";
            _en["VideoCodec"] = "Video Type";
            _en["HwAccel"] = "Graphics Card Acceleration";
            _en["Crf"] = "Quality & File Size";
            _en["CrfGuide"] = "Higher Quality (Larger File)  -  Balanced (Default)  -  Smallest File";
            _en["Preset"] = "Conversion Speed";
            _en["Tune"] = "Content Type";
            _en["PixFmt"] = "Color Mode";
            _en["Resolution"] = "Video Size";
            _en["ScaleMode"] = "Screen Fit Mode";
            _en["Fps"] = "Motion Smoothness (FPS)";

            _en["AudioOutputSettings"] = "Sound & Save Location";
            _en["AudioCodec"] = "Sound Type";
            _en["AudioBitrate"] = "Sound Quality";
            _en["SampleRate"] = "Sound Clarity";
            _en["Container"] = "File Format";
            _en["FastStart"] = "Optimize for instant web playback";
            _en["AdditionalArgs"] = "Advanced Options (Optional)";

            _en["PresetsOutput"] = "Quick Presets & Save Location";
            _en["QuickPresets"] = "Quick Presets";
            _en["PresetYtTitle"] = "YouTube Video";
            _en["PresetYtDesc"] = "Full HD  •  16:9 Wide";
            _en["PresetShortsTitle"] = "Shorts / Reels";
            _en["PresetShortsDesc"] = "Vertical 9:16  •  Full Screen";
            _en["PresetHqTitle"] = "Best Quality";
            _en["PresetHqDesc"] = "Crisp detail, modern format";
            _en["PresetSmallTitle"] = "Smallest Size";
            _en["PresetSmallDesc"] = "Saves the most disk space";
            _en["PresetFastTitle"] = "Fast Convert";
            _en["PresetFastDesc"] = "Finishes quickly, good quality";
            _en["PresetInstaTitle"] = "Square Post";
            _en["PresetInstaDesc"] = "1:1 Square  •  Social Media";
            _en["OutputFolder"] = "Save To Folder";
            _en["OutputFilename"] = "New File Name";

            _en["CmdPreview"] = "Advanced Command Preview";
            _en["CopyCmd"] = "Copy Command";
            _en["StartCompress"] = "Start Compression";
            _en["Cancel"] = "Cancel";
            _en["AddQueue"] = "Add to Queue";
            _en["ReadyToCompress"] = "Ready to start";
            _en["StartingCompression"] = "Starting...";
            _en["Cancelling"] = "Stopping...";
            _en["CompressionCancelled"] = "Cancelled.";
            _en["CompressionFailed"] = "Something went wrong. Check Logs folder.";
            _en["FinishedIn"] = "Done in {0}";

            _en["CompressFinished"] = "Video compressed successfully";
            _en["PlayVideo"] = "Play Video";
            _en["OpenFolder"] = "Show in Folder";
            _en["LiveLog"] = "Activity Log";
            _en["Clear"] = "Clear";

            _en["AddVideos"] = "Add Videos";
            _en["AddFolder"] = "Add Folder";
            _en["Remove"] = "Remove";
            _en["StartQueue"] = "Start All";
            _en["Pause"] = "Pause";
            _en["Resume"] = "Resume";
            _en["Stop"] = "Stop";
            _en["RetryFailed"] = "Retry Failed";
            _en["ClearDone"] = "Remove Finished";
            _en["ClearAll"] = "Clear List";
            _en["QueueSummary"] = "Total: {0}  •  Waiting: {1}  •  Done: {2}  •  Failed: {3}";
            _en["HistorySummary"] = "Videos: {0}  •  Total Space Saved: {1}";

            _en["Refresh"] = "Refresh";
            _en["ClearHistory"] = "Clear History";
            _en["Date"] = "Date";
            _en["FileName"] = "File Name";
            _en["InputSize"] = "Before";
            _en["OutputSize"] = "After";
            _en["SavedSize"] = "Saved";
            _en["Reduction"] = "Space Saved";
            _en["Duration"] = "Time Taken";
            _en["Status"] = "Status";
            _en["Progress"] = "Progress";
            _en["Speed"] = "Speed";
            _en["OutputPath"] = "Saved Location";
            _en["Summary"] = "Settings";
            _en["ColId"] = "#";

            _en["StatusWaiting"] = "Waiting";
            _en["StatusProcessing"] = "Working";
            _en["StatusCompleted"] = "Done";
            _en["StatusFailed"] = "Failed";
            _en["StatusCancelled"] = "Cancelled";
            _en["StatusPaused"] = "Paused";

            _en["ReScan"] = "Check Again";
            _en["SupportedVideo"] = "Available Video Types";
            _en["SupportedAudio"] = "Available Sound Types";
            _en["SupportedHw"] = "Graphics Card Support";
            _en["VersionLabel"] = "Engine Version";
            _en["DatabaseLabel"] = "History File";
            _en["NoHwAccels"] = "No graphics card acceleration reported.";

            _en["SettingsTitle"] = "Settings";
            _en["SettingsWindowTitle"] = "Settings — Video Compressor";
            _en["AppearanceSection"] = "Appearance & Language";
            _en["ThemeLabel"] = "App Theme";
            _en["LanguageLabel"] = "Language";
            _en["FFmpegExecs"] = "Video Engine Files";
            _en["FfmpegPathLabel"] = "ffmpeg.exe Location";
            _en["FfprobePathLabel"] = "ffprobe.exe Location";
            _en["AutoDetect"] = "Find Automatically";
            _en["Defaults"] = "Default Choices";
            _en["DeleteIncomplete"] = "Delete unfinished files if cancelled or failed";
            _en["SqliteDb"] = "Storage & Error Logs";
            _en["Save"] = "Save Settings";

            // Friendly Dropdown Options
            _en["OptOriginal"] = "Same as Original";
            _en["OptNone"] = "Standard";
            _en["OptTuneFilm"] = "Movie / Real Video";
            _en["OptTuneAnim"] = "Animation / Cartoon";
            _en["OptTuneGrain"] = "Grainy / Film Look";
            _en["OptTuneStill"] = "Slideshow / Still Image";
            _en["OptTuneFastDecode"] = "Smooth Playback";
            _en["OptTuneZeroLatency"] = "Live / Low Delay";
            _en["OptScaleCrop"] = "Fill Screen (Crop Edges)";
            _en["OptScaleLeft"] = "Fill Screen (Focus Left)";
            _en["OptScaleRight"] = "Fill Screen (Focus Right)";
            _en["OptScaleBlur"] = "Fit with Blurred Sides";
            _en["OptScaleFit"] = "Keep Full Frame (Black Bars)";
            _en["OptScaleStretch"] = "Stretch to Fit";
            _en["OptRes1080pShort"] = "Vertical Full HD (1080x1920)";
            _en["OptRes720pShort"] = "Vertical HD (720x1280)";
            _en["OptRes4kShort"] = "Vertical 4K (2160x3840)";
            _en["OptRes1080p"] = "Full HD (1920x1080)";
            _en["OptRes720p"] = "HD (1280x720)";
            _en["OptRes1440p"] = "2K (2560x1440)";
            _en["OptRes4k"] = "4K Ultra HD (3840x2160)";
            _en["OptRes480p"] = "Standard (854x480)";
            _en["OptRes360p"] = "Small (640x360)";
            _en["OptRes1080Sq"] = "Square HD (1080x1080)";
            _en["OptRes720Sq"] = "Square (720x720)";
            _en["OptAudioCopy"] = "Keep Original Sound";
            _en["OptAudioDisable"] = "Remove Sound";
            _en["OptHwCpu"] = "Processor Only (CPU)";
            _en["OptHwAuto"] = "Automatic";
            _en["OptSpeedUltraFast"] = "Ultra Fast (Larger File)";
            _en["OptSpeedSuperFast"] = "Super Fast";
            _en["OptSpeedVeryFast"] = "Very Fast";
            _en["OptSpeedFaster"] = "Faster";
            _en["OptSpeedFast"] = "Fast";
            _en["OptSpeedMedium"] = "Balanced (Recommended)";
            _en["OptSpeedSlow"] = "High Quality (Slower)";
            _en["OptSpeedSlower"] = "Higher Quality (Slow)";
            _en["OptSpeedVerySlow"] = "Best Compression (Very Slow)";
            _en["OptSpeedPlacebo"] = "Maximum (Extremely Slow)";
            _en["OptCodecH264"] = "Standard MP4 (Best Compatibility)";
            _en["OptCodecH265"] = "Smaller File (High Quality)";
            _en["OptCodecVp9"] = "Web Video (VP9)";
            _en["OptCodecAv1"] = "Modern Compact (AV1)";
            _en["OptCodecMpeg4"] = "Legacy Format (MPEG-4)";
            _en["OptAudioBr64"] = "Low (64k)";
            _en["OptAudioBr96"] = "Basic (96k)";
            _en["OptAudioBr128"] = "Good (128k)";
            _en["OptAudioBr160"] = "Recommended (160k)";
            _en["OptAudioBr192"] = "High (192k)";
            _en["OptAudioBr256"] = "Very High (256k)";
            _en["OptAudioBr320"] = "Maximum (320k)";

            // Dialogs
            _en["DlgFolderMissingTitle"] = "Folder Not Found";
            _en["DlgFolderMissingMsg"] = "This folder does not exist yet.";
            _en["DlgSelectVideoTitle"] = "Choose a Video";
            _en["DlgNoFileTitle"] = "No Video Selected";
            _en["DlgNoFileMsg"] = "Please choose a video file first.";
            _en["DlgCopiedTitle"] = "Copied";
            _en["DlgCopiedMsg"] = "Command copied to clipboard.";
            _en["DlgFfmpegMissingTitle"] = "Engine Not Ready";
            _en["DlgFfmpegMissingMsg"] = "The video engine (ffmpeg.exe) is missing or incomplete. Please check Settings or open the Logs folder for details.";
            _en["DlgOutputReqTitle"] = "Save Location Needed";
            _en["DlgOutputReqMsg"] = "Please choose a save folder and file name.";
            _en["DlgPathConflictTitle"] = "Same File Selected";
            _en["DlgPathConflictMsg"] = "The new file name cannot be the same as the original video.";
            _en["DlgErrorTitle"] = "Error";
            _en["DlgFfmpegErrorTitle"] = "Compression Error";
            _en["DlgUnexpectedError"] = "Unexpected error:";
            _en["DlgAddVideosTitle"] = "Add Videos";
            _en["DlgSelectFolderTitle"] = "Choose Folder";
            _en["DlgNoVideosFoundTitle"] = "No Videos Found";
            _en["DlgNoVideosFoundMsg"] = "No supported video files were found in this folder.";
            _en["DlgAddedTitle"] = "Added";
            _en["DlgAddedMsg"] = "Added {0} video(s) to the list.";
            _en["DlgClearQueueTitle"] = "Clear List";
            _en["DlgClearQueueMsg"] = "Remove all videos from the queue?";
            _en["DlgClearHistoryTitle"] = "Clear History";
            _en["DlgClearHistoryMsg"] = "Delete all saved job history records?";
            _en["DlgClearedTitle"] = "Cleared";
            _en["DlgHistoryClearedMsg"] = "History cleared.";
            _en["DlgRescanDoneTitle"] = "Check Complete";
            _en["DlgRescanDoneMsg"] = "System check finished.";
            _en["DlgExitTitle"] = "Exit App";
            _en["DlgExitMsg"] = "A video is still being compressed. Stop and exit?";
            _en["DlgDetectSuccessTitle"] = "Found";
            _en["DlgDetectSuccessMsg"] = "Video engine found:\n{0}";
            _en["DlgDetectFailTitle"] = "Not Found";
            _en["DlgDetectFailMsg"] = "Could not find ffmpeg.exe automatically. Please select it manually.";
            _en["ResultStatsFormat"] = "Before: {0}  ->  After: {1}  |  Saved: {2} ({3:0.0}%)";

            // Missing Files Dialog (English)
            _en["MissingDialogTitle"] = "Missing Required Files";
            _en["MissingDialogHeading"] = "Some required video engine files are missing";
            _en["MissingDialogSub"] = "Video compression cannot start until the missing libraries are restored.";
            _en["MissingDialogPathLabel"] = "Checked File";
            _en["MissingDialogHint"] = "Download a complete static Windows build of ffmpeg.exe and ffprobe.exe, place them inside the FFmpeg folder, then restart or open Settings to select them.";
            _en["MissingDialogFilesLabel"] = "Missing Files / Libraries";
            _en["MissingDialogLinksLabel"] = "Official Download Sources";
            _en["MissingDialogLinkOfficial"] = "FFmpeg Official Website (ffmpeg.org)";
            _en["MissingDialogLinkGyan"] = "Windows Full Static Build — Gyan.dev (Recommended)";
            _en["MissingDialogLinkBtbn"] = "Windows Builds — BtbN (GitHub Releases)";
            _en["MissingDialogLinkMsys2"] = "MSYS2 (provides libgcc_s_seh-1.dll / zlib1.dll if using a shared build)";
            _en["MissingDialogCopy"] = "Copy Details";
            _en["MissingDialogSettings"] = "Open Settings";
            _en["MissingDialogClose"] = "Close";

            // Arabic (مسميات بسيطة وواضحة للمستخدم العادي)
            _ar["AppTitle"] = "ضاغط الفيديو";
            _ar["AppWindowTitle"] = "ضاغط الفيديو — Video Compressor";
            _ar["AppSubtitle"] = "أداة بسيطة وسريعة لضغط الفيديو";
            _ar["NavSingle"] = "ضغط فيديو";
            _ar["NavQueue"] = "قائمة الفيديوهات";
            _ar["NavHistory"] = "السجل السابق";
            _ar["NavCaps"] = "معلومات الجهاز";
            _ar["NavSettings"] = "الإعدادات";
            _ar["SidebarFooter"] = "v2.1  •  Windows";

            _ar["SectionSingle"] = "ضغط وتحويل فيديو";
            _ar["SectionQueue"] = "قائمة الفيديوهات (دفعة واحدة)";
            _ar["SectionHistory"] = "الفيديوهات السابقة";
            _ar["SectionCaps"] = "معلومات الجهاز والمحرك";

            _ar["FfmpegReady"] = "المحرك جاهز";
            _ar["FfmpegNotFound"] = "المحرك غير جاهز";
            _ar["FfmpegDetecting"] = "جاري الفحص...";
            _ar["OutputDir"] = "مجلد الحفظ";
            _ar["OpenLogsFolder"] = "مجلد الأخطاء";
            _ar["LogsFolderLabel"] = "مجلد السجلات والأخطاء";
            _ar["ThemeSystem"] = "النظام";
            _ar["ThemeDark"] = "داكن";
            _ar["ThemeLight"] = "فاتح";
            _ar["ThemeSystemDesc"] = "اتباع سمة Windows";
            _ar["ThemeDarkDesc"] = "الوضع الداكن";
            _ar["ThemeLightDesc"] = "الوضع الفاتح";
            _ar["LangToggleLabel"] = "English";

            _ar["InputGroup"] = "اختر الفيديو";
            _ar["VideoFile"] = "ملف الفيديو";
            _ar["Browse"] = "اختيار ملف";
            _ar["Analyze"] = "عرض التفاصيل";
            _ar["Analyzing"] = "جاري القراءة...";
            _ar["AnalyzeError"] = "تعذرت قراءة التفاصيل";
            _ar["DragDropHint"] = "اسحب الفيديو وأفلته هنا أو اضغط على اختيار ملف";
            _ar["MetaSize"] = "الحجم";
            _ar["MetaRes"] = "الأبعاد";
            _ar["MetaDuration"] = "المدة";
            _ar["MetaFps"] = "السلاسة";
            _ar["MetaVideo"] = "الصيغة";
            _ar["MetaAudio"] = "الصوت";

            _ar["VideoSettings"] = "إعدادات الفيديو";
            _ar["VideoCodec"] = "نوع الفيديو";
            _ar["HwAccel"] = "تسريع كارت الشاشة";
            _ar["Crf"] = "الجودة وحجم الملف";
            _ar["CrfGuide"] = "جودة أعلى (حجم أكبر)  -  متوازن (موصى به)  -  أصغر حجم";
            _ar["Preset"] = "سرعة التحويل";
            _ar["Tune"] = "نوع المحتوى";
            _ar["PixFmt"] = "جودة الألوان";
            _ar["Resolution"] = "حجم الصورة";
            _ar["ScaleMode"] = "طريقة العرض على الشاشة";
            _ar["Fps"] = "سلاسة الحركة (FPS)";

            _ar["AudioOutputSettings"] = "الصوت ومكان الحفظ";
            _ar["AudioCodec"] = "نوع الصوت";
            _ar["AudioBitrate"] = "جودة الصوت";
            _ar["SampleRate"] = "نقاء الصوت";
            _ar["Container"] = "صيغة الملف النهائي";
            _ar["FastStart"] = "تحسين التشغيل السريع على الإنترنت";
            _ar["AdditionalArgs"] = "خيارات متقدمة (اختياري)";

            _ar["PresetsOutput"] = "إعدادات جاهزة ومكان الحفظ";
            _ar["QuickPresets"] = "إعدادات جاهزة";
            _ar["PresetYtTitle"] = "فيديو يوتيوب";
            _ar["PresetYtDesc"] = "جودة عالية  •  شاشة عريضة";
            _ar["PresetShortsTitle"] = "شورتس وريلز";
            _ar["PresetShortsDesc"] = "عمودي للهاتف  •  ملء الشاشة";
            _ar["PresetHqTitle"] = "أفضل جودة";
            _ar["PresetHqDesc"] = "يحافظ على أدق التفاصيل";
            _ar["PresetSmallTitle"] = "أصغر حجم";
            _ar["PresetSmallDesc"] = "توفير كبير في المساحة";
            _ar["PresetFastTitle"] = "تحويل سريع";
            _ar["PresetFastDesc"] = "ينتهي بسرعة بجودة جيدة";
            _ar["PresetInstaTitle"] = "منشور مربع";
            _ar["PresetInstaDesc"] = "مقاس مربع  •  إنستغرام";
            _ar["OutputFolder"] = "مجلد الحفظ";
            _ar["OutputFilename"] = "اسم الملف الجديد";

            _ar["CmdPreview"] = "الأمر الفني (للمتقدمين)";
            _ar["CopyCmd"] = "نسخ الأمر";
            _ar["StartCompress"] = "ابدأ الضغط";
            _ar["Cancel"] = "إيقاف";
            _ar["AddQueue"] = "أضف للقائمة";
            _ar["ReadyToCompress"] = "جاهز للبدء";
            _ar["StartingCompression"] = "جاري البدء...";
            _ar["Cancelling"] = "جاري الإيقاف...";
            _ar["CompressionCancelled"] = "تم الإيقاف.";
            _ar["CompressionFailed"] = "حدث خطأ. راجع مجلد الأخطاء للتفاصيل.";
            _ar["FinishedIn"] = "اكتمل خلال {0}";

            _ar["CompressFinished"] = "تم ضغط الفيديو بنجاح";
            _ar["PlayVideo"] = "تشغيل الفيديو";
            _ar["OpenFolder"] = "عرض في المجلد";
            _ar["LiveLog"] = "سجل العمليات";
            _ar["Clear"] = "مسح";

            _ar["AddVideos"] = "إضافة فيديوهات";
            _ar["AddFolder"] = "إضافة مجلد";
            _ar["Remove"] = "حذف";
            _ar["StartQueue"] = "تشغيل الكل";
            _ar["Pause"] = "إيقاف مؤقت";
            _ar["Resume"] = "متابعة";
            _ar["Stop"] = "إيقاف";
            _ar["RetryFailed"] = "إعادة المحاولة";
            _ar["ClearDone"] = "حذف المكتمل";
            _ar["ClearAll"] = "مسح القائمة";
            _ar["QueueSummary"] = "الإجمالي: {0}  •  بالانتظار: {1}  •  مكتمل: {2}  •  فشل: {3}";
            _ar["HistorySummary"] = "عدد الفيديوهات: {0}  •  إجمالي المساحة الموفرة: {1}";

            _ar["Refresh"] = "تحديث";
            _ar["ClearHistory"] = "مسح السجل";
            _ar["Date"] = "التاريخ";
            _ar["FileName"] = "اسم الملف";
            _ar["InputSize"] = "قبل الضغط";
            _ar["OutputSize"] = "بعد الضغط";
            _ar["SavedSize"] = "تم توفير";
            _ar["Reduction"] = "نسبة التوفير";
            _ar["Duration"] = "الوقت";
            _ar["Status"] = "الحالة";
            _ar["Progress"] = "التقدم";
            _ar["Speed"] = "السرعة";
            _ar["OutputPath"] = "مكان الحفظ";
            _ar["Summary"] = "الإعدادات";
            _ar["ColId"] = "#";

            _ar["StatusWaiting"] = "بالانتظار";
            _ar["StatusProcessing"] = "جاري العمل";
            _ar["StatusCompleted"] = "مكتمل";
            _ar["StatusFailed"] = "فشل";
            _ar["StatusCancelled"] = "ملغى";
            _ar["StatusPaused"] = "متوقف مؤقتا";

            _ar["ReScan"] = "فحص جديد";
            _ar["SupportedVideo"] = "صيغ الفيديو المتوفرة";
            _ar["SupportedAudio"] = "صيغ الصوت المتوفرة";
            _ar["SupportedHw"] = "دعم كارت الشاشة";
            _ar["VersionLabel"] = "إصدار المحرك";
            _ar["DatabaseLabel"] = "ملف السجل";
            _ar["NoHwAccels"] = "لا يوجد تسريع كارت شاشة متاح.";

            _ar["SettingsTitle"] = "الإعدادات";
            _ar["SettingsWindowTitle"] = "الإعدادات — ضاغط الفيديو";
            _ar["AppearanceSection"] = "المظهر واللغة";
            _ar["ThemeLabel"] = "ألوان البرنامج";
            _ar["LanguageLabel"] = "اللغة";
            _ar["FFmpegExecs"] = "ملفات تشغيل الفيديو";
            _ar["FfmpegPathLabel"] = "موقع ملف ffmpeg.exe";
            _ar["FfprobePathLabel"] = "موقع ملف ffprobe.exe";
            _ar["AutoDetect"] = "بحث تلقائي";
            _ar["Defaults"] = "الإعدادات الافتراضية";
            _ar["DeleteIncomplete"] = "حذف الملف غير المكتمل عند الإيقاف أو الخطأ";
            _ar["SqliteDb"] = "التخزين وسجل الأخطاء";
            _ar["Save"] = "حفظ الإعدادات";

            // Friendly Dropdown Options (Arabic)
            _ar["OptOriginal"] = "مثل الأصلي";
            _ar["OptNone"] = "عادي";
            _ar["OptTuneFilm"] = "فيلم / تصوير حقيقي";
            _ar["OptTuneAnim"] = "رسوم متحركة / أنمي";
            _ar["OptTuneGrain"] = "طابع سينمائي";
            _ar["OptTuneStill"] = "عرض صور / شرائح";
            _ar["OptTuneFastDecode"] = "تشغيل خفيف وسريع";
            _ar["OptTuneZeroLatency"] = "بث مباشر بدون تأخير";
            _ar["OptScaleCrop"] = "ملء الشاشة (قص الأطراف)";
            _ar["OptScaleLeft"] = "ملء الشاشة (التركيز يسارا)";
            _ar["OptScaleRight"] = "ملء الشاشة (التركيز يمينا)";
            _ar["OptScaleBlur"] = "خلفية ضبابية للجوانب";
            _ar["OptScaleFit"] = "إظهار كامل (أشرطة سوداء)";
            _ar["OptScaleStretch"] = "تمديد للمقاس بالكامل";
            _ar["OptRes1080pShort"] = "عمودي عالي الجودة (1080x1920)";
            _ar["OptRes720pShort"] = "عمودي HD (720x1280)";
            _ar["OptRes4kShort"] = "عمودي 4K (2160x3840)";
            _ar["OptRes1080p"] = "عالي الجودة Full HD (1920x1080)";
            _ar["OptRes720p"] = "جودة HD (1280x720)";
            _ar["OptRes1440p"] = "جودة 2K (2560x1440)";
            _ar["OptRes4k"] = "جودة فائقة 4K (3840x2160)";
            _ar["OptRes480p"] = "جودة متوسطة (854x480)";
            _ar["OptRes360p"] = "جودة صغيرة (640x360)";
            _ar["OptRes1080Sq"] = "مربع عالي الجودة (1080x1080)";
            _ar["OptRes720Sq"] = "مربع (720x720)";
            _ar["OptAudioCopy"] = "الإبقاء على الصوت الأصلي";
            _ar["OptAudioDisable"] = "بدون صوت";
            _ar["OptHwCpu"] = "المعالج فقط (CPU)";
            _ar["OptHwAuto"] = "تلقائي";
            _ar["OptSpeedUltraFast"] = "فائق السرعة (حجم أكبر)";
            _ar["OptSpeedSuperFast"] = "سريع جدا";
            _ar["OptSpeedVeryFast"] = "سريع جدا (متوازن)";
            _ar["OptSpeedFaster"] = "أسرع";
            _ar["OptSpeedFast"] = "سريع";
            _ar["OptSpeedMedium"] = "متوازن (موصى به)";
            _ar["OptSpeedSlow"] = "جودة عالية (أبطأ)";
            _ar["OptSpeedSlower"] = "جودة أعلى (بطيء)";
            _ar["OptSpeedVerySlow"] = "أفضل ضغط (بطيء جدا)";
            _ar["OptSpeedPlacebo"] = "أقصى ضغط (بطيء للغاية)";
            _ar["OptCodecH264"] = "MP4 عادي (يعمل على كل الأجهزة)";
            _ar["OptCodecH265"] = "حجم أصغر بجودة عالية (H.265)";
            _ar["OptCodecVp9"] = "مناسب للويب (VP9)";
            _ar["OptCodecAv1"] = "ضغط حديث جدا (AV1)";
            _ar["OptCodecMpeg4"] = "صيغة قديمة (MPEG-4)";
            _ar["OptAudioBr64"] = "منخفض (64k)";
            _ar["OptAudioBr96"] = "مقبول (96k)";
            _ar["OptAudioBr128"] = "جيد (128k)";
            _ar["OptAudioBr160"] = "موصى به (160k)";
            _ar["OptAudioBr192"] = "عالي (192k)";
            _ar["OptAudioBr256"] = "عالي جدا (256k)";
            _ar["OptAudioBr320"] = "الأعلى (320k)";

            // Dialogs
            _ar["DlgFolderMissingTitle"] = "المجلد غير موجود";
            _ar["DlgFolderMissingMsg"] = "هذا المجلد غير موجود بعد.";
            _ar["DlgSelectVideoTitle"] = "اختر ملف فيديو";
            _ar["DlgNoFileTitle"] = "لم تختر فيديو";
            _ar["DlgNoFileMsg"] = "يرجى اختيار ملف فيديو أولا.";
            _ar["DlgCopiedTitle"] = "تم النسخ";
            _ar["DlgCopiedMsg"] = "تم نسخ الأمر إلى الحافظة.";
            _ar["DlgFfmpegMissingTitle"] = "المحرك غير جاهز";
            _ar["DlgFfmpegMissingMsg"] = "ملفات تشغيل الفيديو (ffmpeg.exe) غير مكتملة أو غير موجودة. يرجى مراجعة الإعدادات أو فتح مجلد الأخطاء للتفاصيل.";
            _ar["DlgOutputReqTitle"] = "مكان الحفظ مطلوب";
            _ar["DlgOutputReqMsg"] = "يرجى اختيار مجلد الحفظ واسم الملف الجديد.";
            _ar["DlgPathConflictTitle"] = "نفس الملف";
            _ar["DlgPathConflictMsg"] = "لا يمكن حفظ الملف الجديد بنفس اسم ومسار الفيديو الأصلي.";
            _ar["DlgErrorTitle"] = "خطأ";
            _ar["DlgFfmpegErrorTitle"] = "خطأ أثناء الضغط";
            _ar["DlgUnexpectedError"] = "حدث خطأ غير متوقع:";
            _ar["DlgAddVideosTitle"] = "إضافة فيديوهات";
            _ar["DlgSelectFolderTitle"] = "اختيار مجلد";
            _ar["DlgNoVideosFoundTitle"] = "لا توجد فيديوهات";
            _ar["DlgNoVideosFoundMsg"] = "لم يتم العثور على ملفات فيديو مدعومة داخل هذا المجلد.";
            _ar["DlgAddedTitle"] = "تمت الإضافة";
            _ar["DlgAddedMsg"] = "تمت إضافة {0} فيديو إلى القائمة.";
            _ar["DlgClearQueueTitle"] = "مسح القائمة";
            _ar["DlgClearQueueMsg"] = "هل تريد حذف كل الفيديوهات من القائمة؟";
            _ar["DlgClearHistoryTitle"] = "مسح السجل";
            _ar["DlgClearHistoryMsg"] = "هل تريد مسح سجل الفيديوهات السابقة بالكامل؟";
            _ar["DlgClearedTitle"] = "تم المسح";
            _ar["DlgHistoryClearedMsg"] = "تم مسح السجل بنجاح.";
            _ar["DlgRescanDoneTitle"] = "تم الفحص";
            _ar["DlgRescanDoneMsg"] = "انتهى فحص الجهاز بنجاح.";
            _ar["DlgExitTitle"] = "تأكيد الخروج";
            _ar["DlgExitMsg"] = "ما زال هناك فيديو قيد الضغط. هل تريد الإيقاف والخروج؟";
            _ar["DlgDetectSuccessTitle"] = "تم العثور على المحرك";
            _ar["DlgDetectSuccessMsg"] = "تم العثور على ملفات الفيديو:\n{0}";
            _ar["DlgDetectFailTitle"] = "غير موجود";
            _ar["DlgDetectFailMsg"] = "تعذر العثور على ffmpeg.exe تلقائيا. يرجى تحديده يدويا.";
            _ar["ResultStatsFormat"] = "قبل: {0}  ->  بعد: {1}  |  تم توفير: {2} ({3:0.0}%)";

            // Missing Files Dialog (Arabic)
            _ar["MissingDialogTitle"] = "ملفات مطلوبة مفقودة";
            _ar["MissingDialogHeading"] = "توجد ملفات ناقصة مطلوبة لتشغيل البرنامج";
            _ar["MissingDialogSub"] = "لن يتمكن البرنامج من ضغط الفيديوهات حتى يتم توفير المكتبات المفقودة.";
            _ar["MissingDialogPathLabel"] = "الملف الذي تم فحصه";
            _ar["MissingDialogHint"] = "قم بتحميل نسخة كاملة (Static) من ملفات ffmpeg.exe و ffprobe.exe وضعها داخل مجلد FFmpeg، أو اختر مسارها من الإعدادات.";
            _ar["MissingDialogFilesLabel"] = "الملفات أو المكتبات الناقصة";
            _ar["MissingDialogLinksLabel"] = "روابط التحميل الرسمية للمكتبة";
            _ar["MissingDialogLinkOfficial"] = "الموقع الرسمي لـ FFmpeg (ffmpeg.org)";
            _ar["MissingDialogLinkGyan"] = "نسخة Windows الكاملة Static — Gyan.dev (موصى بها)";
            _ar["MissingDialogLinkBtbn"] = "إصدارات Windows — BtbN (GitHub)";
            _ar["MissingDialogLinkMsys2"] = "موقع MSYS2 (لمكتبات libgcc_s_seh-1.dll و zlib1.dll للنسخ الديناميكية)";
            _ar["MissingDialogCopy"] = "نسخ التفاصيل";
            _ar["MissingDialogSettings"] = "فتح الإعدادات";
            _ar["MissingDialogClose"] = "إغلاق";
        }
    }
}
