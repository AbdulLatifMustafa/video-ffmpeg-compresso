using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace FFmpegVideoCompressor.Services
{
    public enum AppThemeMode
    {
        System,
        Dark,
        Light
    }

    public sealed class ThemeService : IThemeService
    {
        private static ThemeService? _instance;
        private static readonly object _lock = new();

        public static ThemeService Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        _instance ??= new ThemeService();
                    }
                }
                return _instance;
            }
        }

        private const string DarkThemeUri = "Themes/WindowsDarkTheme.xaml";
        private const string LightThemeUri = "Themes/WindowsLightTheme.xaml";

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public AppThemeMode CurrentMode { get; private set; } = AppThemeMode.System;
        public bool IsDarkActive { get; private set; } = true;
        public event Action? ThemeChanged;

        private bool _listeningToSystemEvents;

        public void Initialize(string? savedThemeMode)
        {
            if (!_listeningToSystemEvents)
            {
                SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
                _listeningToSystemEvents = true;
            }

            ApplyTheme(ParseMode(savedThemeMode));
        }

        public void Shutdown()
        {
            if (_listeningToSystemEvents)
            {
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                _listeningToSystemEvents = false;
            }
        }

        public static AppThemeMode ParseMode(string? mode)
        {
            if (string.IsNullOrWhiteSpace(mode)) return AppThemeMode.System;

            return mode.Trim().ToLowerInvariant() switch
            {
                "dark" => AppThemeMode.Dark,
                "light" => AppThemeMode.Light,
                _ => AppThemeMode.System
            };
        }

        public void ApplyTheme(AppThemeMode mode)
        {
            CurrentMode = mode;
            bool useDark = mode switch
            {
                AppThemeMode.Dark => true,
                AppThemeMode.Light => false,
                _ => !IsWindowsLightTheme()
            };

            IsDarkActive = useDark;

            var app = Application.Current;
            if (app == null) return;

            var targetUri = new Uri(useDark ? DarkThemeUri : LightThemeUri, UriKind.Relative);
            var dictionaries = app.Resources.MergedDictionaries;

            // Remove existing theme dictionary (Dark/Light only; keep SharedStyles.xaml)
            var existingTheme = dictionaries.FirstOrDefault(d =>
                d.Source != null &&
                (d.Source.OriginalString.Contains("WindowsDarkTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                 d.Source.OriginalString.Contains("WindowsLightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                 d.Source.OriginalString.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase)));

            var newThemeDict = new ResourceDictionary { Source = targetUri };

            if (existingTheme != null)
            {
                int index = dictionaries.IndexOf(existingTheme);
                dictionaries.RemoveAt(index);
                dictionaries.Insert(index, newThemeDict);
            }
            else
            {
                dictionaries.Insert(0, newThemeDict);
            }

            // Override accent palette dynamically using the user's Windows accent color
            ApplyWindowsAccentColor(app.Resources, useDark);

            // Sync native Windows title bars for all open windows
            foreach (Window win in app.Windows)
            {
                ApplyWindowChrome(win);
            }

            ThemeChanged?.Invoke();
        }

        public void ApplyWindowChrome(Window window)
        {
            if (window == null) return;

            var helper = new WindowInteropHelper(window);
            if (helper.Handle == IntPtr.Zero)
            {
                window.SourceInitialized += (_, _) => SetDwmAttributes(new WindowInteropHelper(window).Handle, IsDarkActive);
                return;
            }

            SetDwmAttributes(helper.Handle, IsDarkActive);
        }

        private static void SetDwmAttributes(IntPtr hwnd, bool isDark)
        {
            if (hwnd == IntPtr.Zero) return;

            try
            {
                int darkValue = isDark ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkValue, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref darkValue, sizeof(int));
                }

                int cornerPref = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
            }
            catch
            {
                // Older Windows versions may not support all DWM attributes
            }
        }

        private static bool IsWindowsLightTheme()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                if (key?.GetValue("AppsUseLightTheme") is int value)
                {
                    return value == 1;
                }
            }
            catch { }

            return false;
        }

        private static Color GetWindowsAccentColor()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
                if (key?.GetValue("AccentColor") is int abgr)
                {
                    byte r = (byte)(abgr & 0xFF);
                    byte g = (byte)((abgr >> 8) & 0xFF);
                    byte b = (byte)((abgr >> 16) & 0xFF);
                    var candidate = Color.FromRgb(r, g, b);
                    if (GetSaturation(candidate) >= 0.25 && (r + g + b) > 60)
                    {
                        return candidate;
                    }
                }
            }
            catch { }

            try
            {
                var glass = SystemParameters.WindowGlassColor;
                var candidate = Color.FromRgb(glass.R, glass.G, glass.B);
                if (GetSaturation(candidate) >= 0.25 && (glass.R + glass.G + glass.B) > 60)
                {
                    return candidate;
                }
            }
            catch { }

            // Fallback to authentic Windows 10/11 Blue when system accent is neutral gray
            return Color.FromRgb(0x00, 0x78, 0xD4);
        }

        private static double GetSaturation(Color c)
        {
            double max = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0;
            double min = Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0;
            if (max <= 0.001) return 0;
            return (max - min) / max;
        }

        private static void ApplyWindowsAccentColor(ResourceDictionary resources, bool isDark)
        {
            Color baseAccent = GetWindowsAccentColor();

            Color primaryFill;
            Color primaryHover;
            Color primaryPressed;
            Color primaryText;
            Color selectionBg;

            if (isDark)
            {
                primaryFill = ClampLuminance(baseAccent, 0.28, 0.48);
                primaryHover = AdjustBrightness(primaryFill, 1.15);
                primaryPressed = AdjustBrightness(primaryFill, 0.85);
                primaryText = MixColors(baseAccent, Colors.White, 0.30);
                selectionBg = MixColors(Color.FromRgb(0x1E, 0x1E, 0x1E), primaryFill, 0.32);
            }
            else
            {
                primaryFill = ClampLuminance(baseAccent, 0.20, 0.42);
                primaryHover = AdjustBrightness(primaryFill, 1.12);
                primaryPressed = AdjustBrightness(primaryFill, 0.84);
                primaryText = ClampLuminance(baseAccent, 0.16, 0.36);
                selectionBg = MixColors(Colors.White, primaryFill, 0.14);
            }

            resources["BrushPrimary"] = new SolidColorBrush(primaryText);
            resources["BrushPrimaryFill"] = new SolidColorBrush(primaryFill);
            resources["BrushPrimaryHover"] = new SolidColorBrush(primaryHover);
            resources["BrushPrimaryPressed"] = new SolidColorBrush(primaryPressed);
            resources["BrushSelectionBackground"] = new SolidColorBrush(selectionBg);
            resources["BrushSelectionBorder"] = new SolidColorBrush(primaryText);
            resources["BrushInfo"] = new SolidColorBrush(primaryText);
        }

        private static Color ClampLuminance(Color c, double minLum, double maxLum)
        {
            double lum = GetLuminance(c);
            if (lum < minLum)
            {
                double t = (minLum - lum) / Math.Max(0.01, 1.0 - lum);
                return MixColors(c, Colors.White, Math.Min(0.65, t));
            }
            if (lum > maxLum)
            {
                double t = (lum - maxLum) / Math.Max(0.01, lum);
                return MixColors(c, Colors.Black, Math.Min(0.65, t));
            }
            return c;
        }

        private static double GetLuminance(Color c)
        {
            return (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
        }

        private static Color MixColors(Color a, Color b, double amountB)
        {
            double t = Math.Max(0, Math.Min(1, amountB));
            byte r = (byte)Math.Round(a.R + (b.R - a.R) * t);
            byte g = (byte)Math.Round(a.G + (b.G - a.G) * t);
            byte bl = (byte)Math.Round(a.B + (b.B - a.B) * t);
            return Color.FromRgb(r, g, bl);
        }

        private static Color AdjustBrightness(Color c, double factor)
        {
            byte r = (byte)Math.Max(0, Math.Min(255, Math.Round(c.R * factor)));
            byte g = (byte)Math.Max(0, Math.Min(255, Math.Round(c.G * factor)));
            byte b = (byte)Math.Max(0, Math.Min(255, Math.Round(c.B * factor)));
            return Color.FromRgb(r, g, b);
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (CurrentMode != AppThemeMode.System) return;
            if (e.Category == UserPreferenceCategory.General ||
                e.Category == UserPreferenceCategory.Color ||
                e.Category == UserPreferenceCategory.VisualStyle)
            {
                Application.Current?.Dispatcher.BeginInvoke(() => ApplyTheme(AppThemeMode.System));
            }
        }
    }
}
