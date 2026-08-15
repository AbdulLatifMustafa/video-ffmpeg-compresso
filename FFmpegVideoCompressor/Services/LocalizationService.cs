using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace FFmpegVideoCompressor.Services
{
    public enum AppLanguage
    {
        English,
        Arabic
    }

    public class LocalizationService : INotifyPropertyChanged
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

        public event PropertyChangedEventHandler? PropertyChanged;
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
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsArabic)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FlowDirectionString)));
                LanguageChanged?.Invoke();
            }
        }

        public bool IsArabic => CurrentLanguage == AppLanguage.Arabic;
        public string FlowDirectionString => IsArabic ? "RightToLeft" : "LeftToRight";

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
            // English
            _en["AppTitle"] = "FFmpeg Video Compressor";
            _en["AppSubtitle"] = "Ultra Video Transcoding Studio";
            _en["NavSingle"] = "Single Video";
            _en["NavQueue"] = "Batch Queue";
            _en["NavHistory"] = "History Log";
            _en["NavCaps"] = "Capabilities";
            _en["NavSettings"] = "Settings";
            
            _en["SectionSingle"] = "Single Video Compression";
            _en["SectionQueue"] = "Batch Queue Processing";
            _en["SectionHistory"] = "Compression History (SQLite)";
            _en["SectionCaps"] = "FFmpeg & System Capabilities";

            _en["FfmpegReady"] = "FFmpeg Ready";
            _en["FfmpegNotFound"] = "FFmpeg Not Found";
            _en["FfmpegDetecting"] = "Detecting FFmpeg...";
            _en["OutputDir"] = "Output Folder";

            _en["InputGroup"] = "Input Video File";
            _en["VideoFile"] = "Video File Path";
            _en["Browse"] = "Browse";
            _en["Analyze"] = "Analyze";
            _en["DragDropHint"] = "Drag & Drop your video file here or click Browse to start";
            _en["MetaSize"] = "Size";
            _en["MetaRes"] = "Resolution";
            _en["MetaDuration"] = "Duration";
            _en["MetaFps"] = "FPS";
            _en["MetaVideo"] = "Codec";
            _en["MetaAudio"] = "Audio";

            _en["VideoSettings"] = "Video Encoding Settings";
            _en["VideoCodec"] = "Video Codec";
            _en["HwAccel"] = "Hardware Acceleration";
            _en["Crf"] = "Quality Constant (CRF)";
            _en["CrfGuide"] = "0 (Lossless) ◄── 18 (HQ) ── 22 (Default) ── 28 ──► 51 (Smallest)";
            _en["Preset"] = "Speed Preset";
            _en["Tune"] = "Tune Profile";
            _en["PixFmt"] = "Pixel Format";
            _en["Resolution"] = "Resolution Scale";
            _en["ScaleMode"] = "Framing / Scale Mode";
            _en["Fps"] = "Frame Rate (FPS)";

            _en["AudioOutputSettings"] = "Audio & Destination Settings";
            _en["AudioCodec"] = "Audio Codec";
            _en["AudioBitrate"] = "Audio Bitrate";
            _en["SampleRate"] = "Audio Sample Rate";
            _en["Container"] = "Container Format";
            _en["FastStart"] = "Enable Web Fast Start (+faststart)";
            _en["AdditionalArgs"] = "Additional FFmpeg Arguments";

            _en["PresetsOutput"] = "Quick Optimization Presets";
            _en["QuickPresets"] = "Quick Presets";
            _en["PresetYtTitle"] = "YouTube 1080p";
            _en["PresetYtDesc"] = "16:9 • H.264 • 1080p";
            _en["PresetShortsTitle"] = "YouTube Shorts";
            _en["PresetShortsDesc"] = "9:16 • 1080x1920 • Vertical";
            _en["PresetHqTitle"] = "High Quality";
            _en["PresetHqDesc"] = "H.265 • Slow • CRF 18";
            _en["PresetSmallTitle"] = "Small File";
            _en["PresetSmallDesc"] = "H.265 • CRF 26 • 128k";
            _en["PresetFastTitle"] = "Fast Encode";
            _en["PresetFastDesc"] = "H.264 • Fast • CRF 23";
            _en["PresetInstaTitle"] = "Instagram (1:1)";
            _en["PresetInstaDesc"] = "1:1 • 1080x1080 • Square";
            _en["OutputFolder"] = "Output Directory";
            _en["OutputFilename"] = "Output File Name";

            _en["CmdPreview"] = "Live FFmpeg Command Preview";
            _en["CopyCmd"] = "Copy Command";
            _en["StartCompress"] = "START COMPRESSION";
            _en["Cancel"] = "CANCEL";
            _en["AddQueue"] = "Add to Queue";
            _en["ReadyToCompress"] = "Ready to compress";

            _en["CompressFinished"] = "Compression Finished Successfully!";
            _en["PlayVideo"] = "Play Video";
            _en["OpenFolder"] = "Open Folder";
            _en["LiveLog"] = "Live FFmpeg Console Log";
            _en["Clear"] = "Clear";

            _en["AddVideos"] = "Add Videos";
            _en["AddFolder"] = "Add Folder";
            _en["Remove"] = "Remove Selected";
            _en["StartQueue"] = "START QUEUE";
            _en["Pause"] = "Pause";
            _en["Resume"] = "Resume";
            _en["Stop"] = "Stop";
            _en["RetryFailed"] = "Retry Failed";
            _en["ClearDone"] = "Clear Done";
            _en["ClearAll"] = "Clear All";

            _en["Refresh"] = "Refresh";
            _en["ClearHistory"] = "Clear History";
            _en["Date"] = "Date";
            _en["FileName"] = "File Name";
            _en["InputSize"] = "Input Size";
            _en["OutputSize"] = "Output Size";
            _en["SavedSize"] = "Saved Size";
            _en["Reduction"] = "Reduction";
            _en["Duration"] = "Duration";
            _en["Status"] = "Status";
            _en["Progress"] = "Progress";
            _en["Speed"] = "Speed";
            _en["OutputPath"] = "Output Path";
            _en["Summary"] = "Settings Summary";

            _en["ReScan"] = "Re-scan Capabilities";
            _en["SupportedVideo"] = "Supported Video Encoders";
            _en["SupportedAudio"] = "Supported Audio Encoders";
            _en["SupportedHw"] = "Hardware Acceleration Encoders";

            _en["SettingsTitle"] = "Preferences & Settings";
            _en["FFmpegExecs"] = "FFmpeg Executables";
            _en["AutoDetect"] = "Auto-Detect";
            _en["Defaults"] = "Default Compression Preferences";
            _en["DeleteIncomplete"] = "Delete incomplete files on error / cancel";
            _en["SqliteDb"] = "SQLite Database & Storage";
            _en["Save"] = "Save Preferences";
            _en["Language"] = "Language";

            // Arabic (العربية)
            _ar["AppTitle"] = "FFmpeg Video Compressor";
            _ar["AppSubtitle"] = "استوديو ضغط وتحويل الفيديو الاحترافي";
            _ar["NavSingle"] = "فيديو فردي";
            _ar["NavQueue"] = "طابور المعالجة";
            _ar["NavHistory"] = "سجل العمليات";
            _ar["NavCaps"] = "إمكانيات النظام";
            _ar["NavSettings"] = "الإعدادات";

            _ar["SectionSingle"] = "ضغط وتحويل فيديو فردي";
            _ar["SectionQueue"] = "معالجة طابور الفيديوهات بالدفعات";
            _ar["SectionHistory"] = "سجل عمليات الضغط السابقة (SQLite)";
            _ar["SectionCaps"] = "إمكانيات FFmpeg ومسرعات كروت الشاشة";

            _ar["FfmpegReady"] = "FFmpeg جاهز للعمل";
            _ar["FfmpegNotFound"] = "FFmpeg غير موجود";
            _ar["FfmpegDetecting"] = "جاري فحص FFmpeg...";
            _ar["OutputDir"] = "مجلد الإخراج";

            _ar["InputGroup"] = "ملف الفيديو المدخل";
            _ar["VideoFile"] = "مسار ملف الفيديو";
            _ar["Browse"] = "استعراض";
            _ar["Analyze"] = "تحليل";
            _ar["DragDropHint"] = "اسحب وأفلت ملف الفيديو هنا أو اضغط على استعراض";
            _ar["MetaSize"] = "الحجم";
            _ar["MetaRes"] = "الدقة";
            _ar["MetaDuration"] = "المدة";
            _ar["MetaFps"] = "الإطارات";
            _ar["MetaVideo"] = "الترميز";
            _ar["MetaAudio"] = "الصوت";

            _ar["VideoSettings"] = "إعدادات ترميز الفيديو";
            _ar["VideoCodec"] = "ترميز الفيديو (Video Codec)";
            _ar["HwAccel"] = "تسريع كارت الشاشة (HW Accel)";
            _ar["Crf"] = "مستوى الجودة (CRF)";
            _ar["CrfGuide"] = "0 (بدون فقد) ◄── 18 (جودة فائقة) ── 22 (افتراضي) ──► 51 (أصغر حجم)";
            _ar["Preset"] = "سرعة الترميز (Speed Preset)";
            _ar["Tune"] = "الضبط الدقيق (Tune)";
            _ar["PixFmt"] = "صيغة الألوان (Pixel Format)";
            _ar["Resolution"] = "أبعاد الفيديو (Resolution)";
            _ar["ScaleMode"] = "نمط التأطير والتحجيم (Scale Mode)";
            _ar["Fps"] = "معدل الإطارات (FPS)";

            _ar["AudioOutputSettings"] = "إعدادات الصوت ومكان الحفظ";
            _ar["AudioCodec"] = "ترميز الصوت (Audio Codec)";
            _ar["AudioBitrate"] = "معدل البت للصوت";
            _ar["SampleRate"] = "معدل العينات (Sample Rate)";
            _ar["Container"] = "صيغة الملف (الحاوية)";
            _ar["FastStart"] = "تفعيل التشغيل السريع على الويب (+faststart)";
            _ar["AdditionalArgs"] = "أوامر FFmpeg إضافية مخصصة";

            _ar["PresetsOutput"] = "القوالب الجاهزة للضغط السريع";
            _ar["QuickPresets"] = "قوالب سريعة";
            _ar["PresetYtTitle"] = "يوتيوب 1080p";
            _ar["PresetYtDesc"] = "16:9 • H.264 • 1080p";
            _ar["PresetShortsTitle"] = "يوتيوب شورتس (9:16)";
            _ar["PresetShortsDesc"] = "9:16 عمودي • 1080x1920";
            _ar["PresetHqTitle"] = "جودة عالية فائقة";
            _ar["PresetHqDesc"] = "H.265 • Slow • CRF 18";
            _ar["PresetSmallTitle"] = "أصغر حجم ممكن";
            _ar["PresetSmallDesc"] = "H.265 • CRF 26 • 128k";
            _ar["PresetFastTitle"] = "ضغط سريع";
            _ar["PresetFastDesc"] = "H.264 • Fast • CRF 23";
            _ar["PresetInstaTitle"] = "مربع إنستغرام (1:1)";
            _ar["PresetInstaDesc"] = "1:1 مربع • 1080x1080";
            _ar["OutputFolder"] = "مجلد الحفظ";
            _ar["OutputFilename"] = "اسم الملف الناتج";

            _ar["CmdPreview"] = "معاينة حية لأمر FFmpeg";
            _ar["CopyCmd"] = "نسخ الأمر";
            _ar["StartCompress"] = "بدء ضغط الفيديو";
            _ar["Cancel"] = "إلغاء العملية";
            _ar["AddQueue"] = "إضافة للطابور";
            _ar["ReadyToCompress"] = "جاهز للضغط";

            _ar["CompressFinished"] = "تمت عملية الضغط بنجاح تام!";
            _ar["PlayVideo"] = "تشغيل الفيديو";
            _ar["OpenFolder"] = "فتح المجلد";
            _ar["LiveLog"] = "سجل أوامر FFmpeg المباشر";
            _ar["Clear"] = "مسح";

            _ar["AddVideos"] = "إضافة فيديوهات";
            _ar["AddFolder"] = "إضافة مجلد";
            _ar["Remove"] = "حذف المحدد";
            _ar["StartQueue"] = "بدء المعالجة";
            _ar["Pause"] = "إيقاف مؤقت";
            _ar["Resume"] = "استئناف";
            _ar["Stop"] = "إيقاف";
            _ar["RetryFailed"] = "إعادة الفاشل";
            _ar["ClearDone"] = "مسح المكتمل";
            _ar["ClearAll"] = "مسح الكل";

            _ar["Refresh"] = "تحديث";
            _ar["ClearHistory"] = "مسح السجل";
            _ar["Date"] = "التاريخ";
            _ar["FileName"] = "اسم الملف";
            _ar["InputSize"] = "الحجم الأصلي";
            _ar["OutputSize"] = "الحجم الجديد";
            _ar["SavedSize"] = "الحجم الموفر";
            _ar["Reduction"] = "نسبة التوفير";
            _ar["Duration"] = "المدة";
            _ar["Status"] = "الحالة";
            _ar["Progress"] = "التقدم";
            _ar["Speed"] = "السرعة";
            _ar["OutputPath"] = "مسار الإخراج";
            _ar["Summary"] = "ملخص الإعدادات";

            _ar["ReScan"] = "إعادة فحص الإمكانيات";
            _ar["SupportedVideo"] = "مرمزات الفيديو المدعومة";
            _ar["SupportedAudio"] = "مرمزات الصوت المدعومة";
            _ar["SupportedHw"] = "مسرعات العتاد وكروت الشاشة";

            _ar["SettingsTitle"] = "التفضيلات والإعدادات";
            _ar["FFmpegExecs"] = "مسارات ملفات FFmpeg التنفيذية";
            _ar["AutoDetect"] = "اكتشاف تلقائي";
            _ar["Defaults"] = "التفضيلات الافتراضية للضغط";
            _ar["DeleteIncomplete"] = "حذف الملفات غير المكتملة عند الإلغاء أو الخطأ";
            _ar["SqliteDb"] = "قاعدة بيانات SQLite وتخزين البيانات";
            _ar["Save"] = "حفظ التفضيلات";
            _ar["Language"] = "اللغة";
        }
    }
}
