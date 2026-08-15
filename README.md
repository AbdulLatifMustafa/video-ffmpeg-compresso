# 🎬 FFmpeg Video Compressor

تطبيق احترافي عالي الأداء لسطح المكتب بنظام **Windows** مبني باستخدام **C# + .NET 8 + Windows Forms (WinForms)**، مخصص لضغط وتحويل ملفات الفيديو بدقة وكفاءة باستخدام **FFmpeg**.

---

## 🌟 المميزات الرئيسية

### 1. واجهة مستخدم حديثة ومظلمة (Modern Dark Theme)
- تصميم Dark Mode مريح للعين مع تقسيم أنيق للـ Panels والـ GroupBoxes.
- دعم كامل للسحب والإفلات (Drag & Drop) للملفات الفردية أو المتعددة.
- معاينة حية لأمر FFmpeg (Command Preview) مع زر للنسخ الفوري بضغطة واحدة (`Copy Command`).

### 2. قراءة وتحليل بيانات الفيديو (FFprobe Integration)
- قراءة وتحديد بيانات الفيديو تلقائيًا عند اختياره باستخدام `ffprobe.exe`:
  - الحجم الأصلي (File Size)
  - الأبعاد والدقة (Resolution)
  - مدة الفيديو بدقة (Duration)
  - ترميز الفيديو (Video Codec)
  - ترميز الصوت ومعدل العينات (Audio Codec & Sample Rate)
  - معدل الإطارات (FPS) والـ Bitrate

### 3. خيارات فيديو متقدمة وديناميكية (Video Settings)
- **ترميز الفيديو (Video Codecs):** اكتشاف تلقائي للـ Encoders المتوفرة في نسختك من FFmpeg (`libx264`, `libx265`, `libvpx-vp9`, `libaom-av1`, `mpeg4`).
- **تسريع العتاد (Hardware Acceleration):** دعم `NVIDIA NVENC`, `Intel QSV`, `AMD AMF`, مع تحويل تلقائي للـ Encoders والـ Presets المتوافقة مع الكارت.
- **التحكم بالجودة (CRF / CQ):** من 0 (Lossless) إلى 51 (Smallest File) مع شريط تمرير وإرشادات توضيحية.
- **سرعة الضغط (Presets):** من `ultrafast` إلى `placebo` و `p1`..`p7` لـ NVENC.
- **الضبط الدقيق (Tune):** `None`, `film`, `animation`, `grain`, `stillimage`, `fastdecode`, `zerolatency`.
- **صيغة الألوان (Pixel Format):** `yuv420p`, `yuv422p`, `yuv444p`, `yuv420p10le` وغيرها.
- **الدقة ومعدل الإطارات:** `Original`, `4K`, `2K`, `1080p`, `720p`, `480p`, أو `Custom Width / Height` و `Custom FPS`.

### 4. إعدادات الصوت والحاويات (Audio & Container)
- **Audio Codecs:** `AAC`, `MP3 (libmp3lame)`, `Opus`, `Vorbis`, `Copy (No Re-encoding)`, `Disable Audio (-an)`.
- **Audio Bitrate:** من `64k` إلى `320k` (افتراضي `160k`).
- **Audio Sample Rate:** `Original`, `44100 Hz`, `48000 Hz`, `96000 Hz`.
- **Containers:** `MP4`, `MKV`, `WebM`, `MOV`, `AVI` مع تغيير الامتداد واقتراح اسم الملف تلقائيًا.
- **Fast Start:** دعم تفعيل `-movflags +faststart` لتشغيل الفيديو فورًا على الويب.

### 5. قوالب ضغط جاهزة (Quick Presets)
- **📺 YouTube 1080p:** ترميز H.264، دقة 1080p، CRF 20، صوت AAC 160k.
- **💎 High Quality:** ترميز H.265، سرعة Slow، CRF 18، صوت AAC 192k.
- **📦 Small File:** ترميز H.265، سرعة Slow، CRF 26، صوت AAC 128k (أصغر حجم مع جودة ممتازة).
- **⚡ Fast Encode:** ترميز H.264، سرعة Fast، CRF 23، صوت AAC 128k.

### 6. نظام معالجة الدفعات والمهام المتعددة (Batch Queue & Threads)
- إضافة عدة ملفات أو مجلد كامل لضغطها في الخلفية بالتتابع.
- تنفيذ المهام عبر **خيوط معالجة خلفية غير متزامنة (Background Threads / Tasks)** تمنع تجمد الواجهة نهائيًا.
- إمكانية الإيقاف المؤقت (Pause)، الاستئناف (Resume)، الإلغاء الآمن (Cancel)، وإعادة المحاولة (Retry Failed).

### 7. قاعدة بيانات SQLite للتخزين واستعادة المهام عند حدوث أي خطأ
- استخدام مكتبة `Microsoft.Data.Sqlite` لإنشاء قاعدة بيانات `compressor.db` في نفس مجلد البرنامج المحمول (Portable).
- حفظ تلقائي لحالة كل ملف في الطابور والنسبة المئوية والإعدادات، مما يتيح استكمال وضمان عدم ضياع المهام والإعدادات حتى عند إغلاق البرنامج أو حدوث خطأ مفاجئ.
- حفظ سجل كامل لعمليات الضغط السابقة (History) يعرض:
  - تاريخ العملية
  - الحجم الأصلي مقابل الحجم المضغوط
  - الحجم الموفر ونسبة التقليص (Reduction %)
  - المدة المستغرقة والـ Status
  - زر لفتح الفيديو أو فتح المجلد مباشرة.

### 8. مراقبة التقدم وسجل مباشر (Real-Time Progress & Live Log)
- شريط تقدم دقيق يعتمد على قراءة `-progress pipe:1`.
- إحصائيات لحظية: نسبة التقدم %، الوقت المنقضي / الإجمالي، سرعة التحويل (Speed X.Xx)، ومعدل الإطارات اللحظي (FPS).
- نافذة سجلات حية (Live Log) مع إمكانية المسح والنسخ.
- بطاقة نتائج نهائية تلخص الحجم قبل وبعد مع أزرار تشغيل الفيديو وفتح المجلد.

---

## 📂 هيكل المشروع (Project Architecture)

```text
FFmpegVideoCompressor/
│
├── FFmpegVideoCompressor.sln              # ملف Solution لـ Visual Studio
│
├── FFmpegVideoCompressor/
│   ├── FFmpegVideoCompressor.csproj       # مشروع .NET 8 WinForms
│   ├── Program.cs                         # نقطة البداية وتشغيل الواجهة
│   ├── MainForm.cs                        # منطق الواجهة الرئيسية
│   ├── MainForm.Designer.cs               # تصميم عناصر التحكم وDark Theme
│   │
│   ├── Forms/
│   │   ├── SettingsForm.cs                # نافذة الإعدادات العامة
│   │   └── SettingsForm.Designer.cs
│   │
│   ├── Data/
│   │   └── DatabaseService.cs             # محرك SQLite (settings, queue, history, presets)
│   │
│   ├── Models/
│   │   ├── VideoInfo.cs                   # معلومات تدفق الفيديو والصوت من ffprobe
│   │   ├── CompressionSettings.cs         # كائن إعدادات الضغط
│   │   ├── FFmpegCapabilities.cs          # الإمكانيات والـ Encoders المكتشفة
│   │   ├── QueueItem.cs                   # عنصر في طابور المعالجة
│   │   ├── AppSettings.cs                 # إعدادات المستخدم العامة
│   │   └── CompressionProgress.cs         # بيانات التقدم اللحظية والنتائج
│   │
│   ├── Services/
│   │   ├── FFmpegService.cs               # البحث عن FFmpeg واكتشاف الإمكانيات
│   │   ├── FFprobeService.cs              # استخراج الميتا داتا عبر ffprobe JSON
│   │   ├── CompressionService.cs          # تشغيل FFmpeg مع Process async وقراءة الـ Output
│   │   ├── QueueManagerService.cs         # إدارة الطابور المتعدد الخيوط ومزامنته مع SQLite
│   │   └── SettingsService.cs             # إدارة وحفظ الإعدادات
│   │
│   ├── Helpers/
│   │   ├── CommandBuilder.cs              # بناء أمر FFmpeg بدقة وتجنب التكرار
│   │   ├── FileSizeHelper.cs              # تحويل البايتات لحجم مقروء وحساب النسب
│   │   ├── ProcessHelper.cs               # تشغيل الأوامر بالخلفية والإنهاء الآمن
│   │   └── DarkTheme.cs                   # ألوان وثيم الوضع المظلم لجميع العناصر
│   │
│   └── FFmpeg/
│       ├── ffmpeg.exe                     # ملف FFmpeg التنفيذي
│       └── ffprobe.exe                    # ملف FFprobe التنفيذي
```

---

## 🛠 متطلبات التشغيل والبناء (Requirements & Build)

### 1. المتطلبات:
- **نظام التشغيل:** Windows 10 / 11 (64-bit)
- **بيئة التشغيل:** .NET 8.0 Desktop Runtime أو .NET SDK 8.0 / 9.0 / 10.0
- **بيئة التطوير:** Visual Studio 2022 / 2026 أو VS Code أو عبر سطر الأوامر `dotnet CLI`.

### 2. البناء والتشغيل عبر سطر الأوامر (CLI):
```bash
# بناء المشروع في وضع Debug
dotnet build FFmpegVideoCompressor.sln

# تشغيل البرنامج
dotnet run --project FFmpegVideoCompressor/FFmpegVideoCompressor.csproj

# أو بناء نسخة Release كاملة
dotnet publish FFmpegVideoCompressor/FFmpegVideoCompressor.csproj -c Release -r win-x64 --self-contained false
```

### 3. فتح المشروع في Visual Studio:
1. انقر نقرًا مزدوجًا على `FFmpegVideoCompressor.sln`.
2. اضغط `F5` أو زر `Start` للتشغيل المباشر.

---

## 🚀 كيفية وضع وتحديث FFmpeg:
البرنامج يبحث تلقائيًا عن `ffmpeg.exe` و `ffprobe.exe` بالترتيب التالي:
1. مجلد `FFmpeg/` الموجود بجانب ملف البرنامج التنفيذي.
2. المجلد نفسه الذي يعمل منه البرنامج (`Application Directory`).
3. مسار النظام العالمي (`PATH`).
4. المجلدات الشائعة مثل `C:\msys64\mingw64\bin` أو `C:\ffmpeg\bin` أو `C:\Program Files\FFmpeg\bin`.
5. المسار المحدد يدويًا داخل نافذة **Settings**.
