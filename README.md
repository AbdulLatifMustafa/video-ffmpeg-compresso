# FFmpeg Video Compressor

A desktop video compression and transcoding application for Windows built with **C#**, **.NET 8**, and **WPF**, powered by **FFmpeg** and **SQLite**.

Language: [English](#english) | [العربية](#arabic)

---

<a id="english"></a>

## Overview

FFmpeg Video Compressor provides a native Windows 11 Fluent-styled interface for compressing, resizing, and converting single videos or large batch queues. The interface supports instant switching between **English (LTR)** and **Arabic (RTL)**, follows your **Windows Light/Dark theme and accent color** automatically, and uses clean vector iconography without emojis.

## Key Features

### 1. Windows 11 Fluent Interface & Theme Integration
- **Three theme modes:** `System` (follows Windows Light/Dark setting and live Windows accent color), `Dark` (Windows 11 Fluent Dark), and `Light` (Windows 11 Fluent Light).
- **Live system sync:** Listens to Windows preference changes and updates colors immediately without restarting.
- **Native title bar integration:** Applies DWM immersive dark mode and rounded window corners on Windows 11.
- **Emoji-free design:** All icons use crisp monochrome vector geometries (`Path` resources).

### 2. Full Bilingual Support (English & Arabic)
- Instant header toggle and Settings selector for `English (LTR)` and `Arabic (RTL)`.
- Automatically mirrors navigation, layout, labels, DataGrid headers, dropdown options, dialogs, and summary bars.
- Preserves `LeftToRight` direction for technical inputs such as file paths, FFmpeg commands, console logs, and encoder lists.

### 3. Media Analysis (FFprobe Integration)
- Automatically inspects selected videos using `ffprobe.exe` and displays file size, resolution, duration, FPS, video codec, and audio codec.
- Supports drag-and-drop for single files (opens directly in Single Video view) or multiple files (adds directly to Batch Queue).

### 4. Encoding Controls & Framing Modes
- **Video Codecs:** `libx264`, `libx265`, `libvpx-vp9`, `libaom-av1`, `mpeg4`, plus auto-detected hardware encoders (`NVENC`, `QSV`, `AMF`).
- **Hardware Acceleration:** `CPU`, `NVIDIA NVENC`, `Intel QSV`, `AMD AMF`, `Auto`.
- **Rate Control:** CRF / CQ slider (`0` lossless to `51` smallest file), encoding speed presets, tune profiles, and pixel formats.
- **Resolution & FPS:** Original, 16:9 (`4K`, `2K`, `1080p`, `720p`, `480p`, `360p`), 9:16 vertical (`Shorts`), and 1:1 square (`Instagram`).
- **Scale / Framing Modes:** Crop to Fill, Left/Right Focus Crop, Blurred Background, Fit (Letterbox/Pillarbox), and Stretch.
- **Audio & Container:** `AAC`, `MP3`, `Opus`, `Vorbis`, stream copy (`Copy`), or disable audio (`-an`), sample rates, containers (`MP4`, `MKV`, `WebM`, `MOV`, `AVI`), and web `+faststart`.

### 5. Quick Presets
| Preset | Resolution / Aspect | Video | Quality | Audio |
| :--- | :--- | :--- | :--- | :--- |
| YouTube 1080p | 1920x1080 (16:9) | H.264 | CRF 20, Medium | AAC 192k |
| YouTube Shorts | 1080x1920 (9:16 Fill) | H.264 | CRF 20, Medium | AAC 192k |
| High Quality | Original | H.265 | CRF 18, Slow | AAC 192k |
| Small File | Original | H.265 | CRF 26, Slow | AAC 128k |
| Fast Encode | Original | H.264 | CRF 23, Fast | AAC 128k |
| Instagram Square | 1080x1080 (1:1) | H.264 | CRF 20, Medium | AAC 160k |

### 6. Batch Queue & SQLite Persistence
- Add multiple videos or entire folders to a background queue.
- Controls for Start, Pause, Resume, Stop, Retry Failed, Clear Completed, and Clear All.
- Live status summary showing total, waiting, completed, and failed items.
- Stores settings, queue state, and compression history in a portable `compressor.db` SQLite database (`Microsoft.Data.Sqlite`).

### 7. Live Command Preview, Progress & History
- Real-time FFmpeg command preview with one-click copy.
- Accurate progress bar and metrics parsed from `-progress pipe:1`.
- Monospace live console log with clear control.
- History table showing input/output size, bytes saved, reduction percentage, duration, status, and total cumulative space saved.

## Project Structure

```text
FFmpegVideoCompressor/
├── FFmpegVideoCompressor.sln
├── README.md
└── FFmpegVideoCompressor/
    ├── FFmpegVideoCompressor.csproj   # .NET 8 WPF project
    ├── App.xaml / App.xaml.cs         # Startup and theme initialization
    ├── MainWindow.xaml / .cs          # Main shell (Single, Queue, History, Capabilities)
    ├── Views/
    │   ├── SettingsWindow.xaml / .cs  # Theme, language, paths, defaults, SQLite settings
    │   └── MissingFilesDialog.xaml/.cs # Themed diagnostic dialog for missing DLLs/engine files
    ├── Themes/
    │   ├── WindowsDarkTheme.xaml      # Windows 11 Fluent Dark tokens
    │   ├── WindowsLightTheme.xaml     # Windows 11 Fluent Light tokens
    │   └── SharedStyles.xaml          # Fluent control templates and vector geometries
    ├── Services/
    │   ├── Interfaces.cs              # Service contracts for clean architecture
    │   ├── LoggerService.cs           # Buffered daily file logger (Logs/ folder)
    │   ├── ThemeService.cs            # Windows theme/accent sync and DWM title bar
    │   ├── LocalizationService.cs     # Bilingual EN/AR dictionary and RTL/LTR binding
    │   ├── FFmpegService.cs           # FFmpeg discovery and parallel capability scan
    │   ├── FFprobeService.cs          # JSON media metadata parsing
    │   ├── CompressionService.cs      # Async FFmpeg execution and throttled progress
    │   ├── QueueManagerService.cs     # Background queue orchestration
    │   └── SettingsService.cs         # Settings load/save wrapper
    ├── Data/
    │   └── DatabaseService.cs         # SQLite storage (settings, queue, history, presets)
    ├── Models/
    │   ├── ObservableObject.cs        # Shared INotifyPropertyChanged base class
    │   ├── AppSettings.cs
    │   ├── ComboOption.cs
    │   ├── CompressionPreset.cs       # Built-in preset definitions
    │   ├── CompressionProgress.cs
    │   ├── CompressionSettings.cs
    │   ├── FFmpegCapabilities.cs
    │   ├── QueueItem.cs
    │   └── VideoInfo.cs
    ├── Helpers/
    │   ├── CommandBuilder.cs
    │   ├── FileSizeHelper.cs
    │   ├── MediaFileHelper.cs         # Shared video extension & filter registry
    │   ├── PeDependencyChecker.cs     # Pre-flight PE import scanner for missing DLLs
    │   └── ProcessHelper.cs
    └── FFmpeg/
        ├── ffmpeg.exe                 # Complete static FFmpeg build (or include DLLs)
        └── ffprobe.exe
```

> Note: Place a **complete static** Windows build of `ffmpeg.exe` and `ffprobe.exe` inside `FFmpeg/` (or include all companion DLLs such as `libgcc_s_seh-1.dll` if using a shared/dynamic build). Runtime errors are automatically recorded in `Logs/errors-YYYY-MM-DD.log`.

## Requirements & Build

### Prerequisites
- Windows 10 / 11 (64-bit)
- .NET 8.0 Desktop Runtime (or .NET SDK 8.0 / 9.0 / 10.0 to build)
- Visual Studio 2022+ or the `dotnet` CLI

### CLI Commands
```powershell
# Restore and build (Debug)
dotnet build FFmpegVideoCompressor.sln

# Run the application
dotnet run --project FFmpegVideoCompressor/FFmpegVideoCompressor.csproj

# Publish Release build for Windows x64
dotnet publish FFmpegVideoCompressor/FFmpegVideoCompressor.csproj -c Release -r win-x64 --self-contained false
```

### FFmpeg Discovery Order
The application searches for `ffmpeg.exe` and `ffprobe.exe` in the following order:
1. `FFmpeg/` folder beside the application executable.
2. The application directory itself.
3. System `PATH` environment variable.
4. Common installation directories (e.g., `C:\ffmpeg\bin`, `C:\Program Files\FFmpeg\bin`, `C:\msys64\mingw64\bin`).
5. Custom path configured in **Settings**.

---

<a id="arabic"></a>

## نظرة عامة

تطبيق **FFmpeg Video Compressor** هو برنامج سطح مكتب لنظام **Windows** مبني باستخدام **C#** و **.NET 8** و **WPF**، مخصص لضغط وتحويل ملفات الفيديو الفردية والدفعات بكفاءة عالية. يتميز التطبيق بواجهة مستوحاة من **Windows 11 Fluent Design** تتطابق مع ألوان النظام وتدعم التبديل الفوري بين **العربية (RTL)** و **الإنجليزية (LTR)** بدون استخدام أي إيموجي.

## المميزات الرئيسية

### 1. تصميم Windows 11 ومزامنة ألوان النظام
- **ثلاثة أوضاع للسمة:** `النظام (System)` لمتابعة سمة Windows الفاتحة أو الداكنة مع لون التمييز (Accent Color) تلقائيا، بالإضافة إلى الوضع `الداكن (Dark)` والوضع `الفاتح (Light)`.
- **تحديث لحظي:** يتفاعل التطبيق مباشرة عند تغيير سمة أو لون التمييز في إعدادات Windows دون الحاجة لإعادة التشغيل.
- **مظهر نافذة أصلي:** تطبيق الوضع الداكن لشريط العنوان وزوايا Windows 11 المستديرة عبر واجهة DWM.
- **خالي تماما من الإيموجي:** جميع الرموز تعتمد على أيقونات متجهة أحادية اللون (`Vector Path`).

### 2. دعم كامل للغتين العربية والإنجليزية
- زر تبديل سريع في الشريط العلوي وقائمة اختيار داخل نافذة الإعدادات.
- عكس اتجاه الواجهة تلقائيا بين `RightToLeft` للعربية و `LeftToRight` للإنجليزية، بما يشمل القوائم وعناوين الجداول والحوارات والخيارات.
- الحفاظ على اتجاه `LeftToRight` للمسارات والأوامر والسجلات وقوائم المرمّزات لضمان وضوحها.

### 3. تحليل الفيديو عبر FFprobe
- قراءة تلقائية لبيانات الفيديو فور اختياره أو سحبه: الحجم، الأبعاد، المدة، معدل الإطارات، ترميز الفيديو، وترميز الصوت.
- دعم السحب والإفلات لملف واحد أو عدة ملفات دفعة واحدة إلى الطابور.

### 4. إعدادات ترميز وتحجيم متقدمة
- **مرمزات الفيديو:** `libx264`، `libx265`، `libvpx-vp9`، `libaom-av1`، `mpeg4`، مع اكتشاف تلقائي لمسرعات العتاد (`NVENC`، `QSV`، `AMF`).
- **التحكم بالجودة والسرعة:** شريط `CRF / CQ` من `0` إلى `51`، سرعات الترميز، ملفات الضبط `Tune`، وصيغ الألوان `Pixel Format`.
- **الدقة والتأطير:** دعم أبعاد 16:9 و 9:16 العمودية (`YouTube Shorts`) و 1:1 المربعة مع أوضاع التأطير: ملء الشاشة (قص)، التركيز يمينا أو يسارا، خلفية ضبابية، ملاءمة بأشرطة سوداء، أو تمديد.
- **الصوت والحاويات:** `AAC`، `MP3`، `Opus`، `Vorbis`، النسخ المباشر (`Copy`)، أو تعطيل الصوت، مع دعم الحاويات `MP4` و `MKV` و `WebM` و `MOV` و `AVI` وخيار `+faststart`.

### 5. القوالب السريعة
- **يوتيوب 1080p:** `H.264`، `1920x1080 (16:9)`، `CRF 20`، صوت `AAC 192k`.
- **يوتيوب شورتس:** `H.264`، `1080x1920 (9:16 ملء الشاشة)`، `CRF 20`، صوت `AAC 192k`.
- **جودة فائقة:** `H.265`، الدقة الأصلية، `Slow`، `CRF 18`، صوت `AAC 192k`.
- **أصغر حجم:** `H.265`، الدقة الأصلية، `Slow`، `CRF 26`، صوت `AAC 128k`.
- **ضغط سريع:** `H.264`، الدقة الأصلية، `Fast`، `CRF 23`، صوت `AAC 128k`.
- **إنستغرام مربع:** `H.264`، `1080x1080 (1:1)`، `CRF 20`، صوت `AAC 160k`.

### 6. طابور الدفعات وقاعدة بيانات SQLite
- إضافة عدة فيديوهات أو مجلد كامل للمعالجة في الخلفية دون تجميد الواجهة.
- أزرار بدء، إيقاف مؤقت، استئناف، إيقاف، إعادة الفاشل، مسح المكتمل، ومسح الكل، مع ملخص عددي مباشر.
- حفظ الإعدادات والطابور وسجل العمليات وإجمالي المساحة الموفرة داخل قاعدة بيانات محمولة `compressor.db`.

### 7. المعاينة المباشرة ومراقبة التقدم
- معاينة حية لأمر FFmpeg مع زر نسخ مباشر.
- شريط تقدم ومؤشرات دقيقة بالوقت والسرعة ومعدل الإطارات.
- سجل تشغيل فوري بنمط خط ثابت (`Cascadia Code / Consolas`).

## متطلبات التشغيل والبناء

- نظام التشغيل: **Windows 10 / 11 (64-bit)**
- بيئة التشغيل: **.NET 8.0 Desktop Runtime** (أو SDK 8.0 / 9.0 / 10.0 للبناء)

```powershell
# بناء المشروع
dotnet build FFmpegVideoCompressor.sln

# تشغيل التطبيق
dotnet run --project FFmpegVideoCompressor/FFmpegVideoCompressor.csproj

# نشر نسخة Release لنظام Windows x64
dotnet publish FFmpegVideoCompressor/FFmpegVideoCompressor.csproj -c Release -r win-x64 --self-contained false
```

## ترتيب البحث التلقائي عن FFmpeg
1. مجلد `FFmpeg/` بجانب الملف التنفيذي للبرنامج.
2. مجلد البرنامج الرئيسي.
3. متغير البيئة `PATH`.
4. المجلدات الشائعة مثل `C:\ffmpeg\bin` و `C:\Program Files\FFmpeg\bin` و `C:\msys64\mingw64\bin`.
5. المسار المحدد يدويا من نافذة **الإعدادات**.
