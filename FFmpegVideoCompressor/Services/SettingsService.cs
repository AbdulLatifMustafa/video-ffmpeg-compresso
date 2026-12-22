using System;
using FFmpegVideoCompressor.Data;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Services
{
    public class SettingsService : ISettingsService
    {
        private readonly DatabaseService _db;
        public AppSettings CurrentSettings { get; private set; }

        public event Action<AppSettings>? SettingsSaved;

        public SettingsService(DatabaseService db)
        {
            _db = db;
            CurrentSettings = _db.LoadAppSettings();
        }

        public void SaveSettings(AppSettings settings)
        {
            CurrentSettings = settings;
            _db.SaveAppSettings(settings);
            SettingsSaved?.Invoke(settings);
        }

        public void Reload()
        {
            CurrentSettings = _db.LoadAppSettings();
        }
    }
}
