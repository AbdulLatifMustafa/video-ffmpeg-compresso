using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using FFmpegVideoCompressor.Models;

namespace FFmpegVideoCompressor.Data
{
    public class DatabaseService
    {
        private static DatabaseService? _instance;
        private static readonly object _lock = new();

        public static DatabaseService Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        _instance ??= new DatabaseService();
                    }
                }
                return _instance;
            }
        }

        public string DatabasePath { get; private set; }
        private readonly string _connectionString;

        public DatabaseService()
        {
            // Set database file in the same folder where the exe runs
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            DatabasePath = Path.Combine(appDir, "compressor.db");

            // If appDir is not writable, fallback gracefully
            try
            {
                string testFile = Path.Combine(appDir, ".db_write_test");
                File.WriteAllText(testFile, "test");
                File.Delete(testFile);
            }
            catch
            {
                string fallbackDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FFmpegVideoCompressor");
                Directory.CreateDirectory(fallbackDir);
                DatabasePath = Path.Combine(fallbackDir, "compressor.db");
            }

            _connectionString = $"Data Source={DatabasePath};";
            InitializeDatabase();
        }

        private SqliteConnection GetConnection()
        {
            var conn = new SqliteConnection(_connectionString);
            conn.Open();
            return conn;
        }

        private void InitializeDatabase()
        {
            using var conn = GetConnection();
            using var cmd = conn.CreateCommand();

            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS settings (
                    key TEXT PRIMARY KEY,
                    value TEXT
                );

                CREATE TABLE IF NOT EXISTS queue_items (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    input_path TEXT NOT NULL,
                    output_path TEXT NOT NULL,
                    status INTEGER NOT NULL DEFAULT 0,
                    progress REAL NOT NULL DEFAULT 0,
                    input_size INTEGER NOT NULL DEFAULT 0,
                    output_size INTEGER NOT NULL DEFAULT 0,
                    duration_seconds REAL NOT NULL DEFAULT 0,
                    settings_json TEXT NOT NULL,
                    error_message TEXT,
                    created_at TEXT NOT NULL,
                    completed_at TEXT
                );

                CREATE TABLE IF NOT EXISTS compression_history (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    input_path TEXT NOT NULL,
                    output_path TEXT NOT NULL,
                    input_size INTEGER NOT NULL DEFAULT 0,
                    output_size INTEGER NOT NULL DEFAULT 0,
                    saved_size INTEGER NOT NULL DEFAULT 0,
                    reduction_pct REAL NOT NULL DEFAULT 0,
                    duration_seconds REAL NOT NULL DEFAULT 0,
                    settings_summary TEXT,
                    error_message TEXT,
                    status TEXT NOT NULL,
                    completed_at TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS custom_presets (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT UNIQUE NOT NULL,
                    description TEXT,
                    settings_json TEXT NOT NULL,
                    created_at TEXT NOT NULL
                );

                CREATE INDEX IF NOT EXISTS idx_queue_status ON queue_items(status);
                CREATE INDEX IF NOT EXISTS idx_history_date ON compression_history(completed_at DESC);
            ";

            cmd.ExecuteNonQuery();
        }

        #region Settings

        public string GetSetting(string key, string defaultValue = "")
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT value FROM settings WHERE key = @key;";
                cmd.Parameters.AddWithValue("@key", key);

                var result = cmd.ExecuteScalar();
                return result != null ? Convert.ToString(result) ?? defaultValue : defaultValue;
            }
            catch
            {
                return defaultValue;
            }
        }

        public void SetSetting(string key, string value)
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO settings (key, value) VALUES (@key, @value)
                    ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                ";
                cmd.Parameters.AddWithValue("@key", key);
                cmd.Parameters.AddWithValue("@value", value);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] SetSetting failed: {ex.Message}");
            }
        }

        public AppSettings LoadAppSettings()
        {
            var settings = new AppSettings();
            try
            {
                string json = GetSetting("AppSettingsJson", string.Empty);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null) return loaded;
                }
            }
            catch { }
            return settings;
        }

        public void SaveAppSettings(AppSettings settings)
        {
            try
            {
                string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                SetSetting("AppSettingsJson", json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] SaveAppSettings failed: {ex.Message}");
            }
        }

        #endregion

        #region Queue Items

        public long InsertQueueItem(QueueItem item)
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO queue_items (
                        input_path, output_path, status, progress, input_size, output_size, 
                        duration_seconds, settings_json, error_message, created_at, completed_at
                    ) VALUES (
                        @input_path, @output_path, @status, @progress, @input_size, @output_size,
                        @duration_seconds, @settings_json, @error_message, @created_at, @completed_at
                    );
                    SELECT last_insert_rowid();
                ";

                string settingsJson = JsonSerializer.Serialize(item.Settings);

                cmd.Parameters.AddWithValue("@input_path", item.InputFilePath);
                cmd.Parameters.AddWithValue("@output_path", item.OutputFilePath);
                cmd.Parameters.AddWithValue("@status", (int)item.Status);
                cmd.Parameters.AddWithValue("@progress", item.ProgressPercentage);
                cmd.Parameters.AddWithValue("@input_size", item.InputSizeBytes);
                cmd.Parameters.AddWithValue("@output_size", item.OutputSizeBytes);
                cmd.Parameters.AddWithValue("@duration_seconds", item.DurationSeconds);
                cmd.Parameters.AddWithValue("@settings_json", settingsJson);
                cmd.Parameters.AddWithValue("@error_message", (object?)item.ErrorMessage ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@created_at", item.CreatedAt.ToString("o"));
                cmd.Parameters.AddWithValue("@completed_at", item.CompletedAt.HasValue ? item.CompletedAt.Value.ToString("o") : DBNull.Value);

                item.Id = Convert.ToInt64(cmd.ExecuteScalar());
                return item.Id;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] InsertQueueItem failed: {ex.Message}");
                return 0;
            }
        }

        public void UpdateQueueItem(QueueItem item)
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    UPDATE queue_items SET
                        output_path = @output_path,
                        status = @status,
                        progress = @progress,
                        output_size = @output_size,
                        error_message = @error_message,
                        completed_at = @completed_at
                    WHERE id = @id;
                ";

                cmd.Parameters.AddWithValue("@id", item.Id);
                cmd.Parameters.AddWithValue("@output_path", item.OutputFilePath);
                cmd.Parameters.AddWithValue("@status", (int)item.Status);
                cmd.Parameters.AddWithValue("@progress", item.ProgressPercentage);
                cmd.Parameters.AddWithValue("@output_size", item.OutputSizeBytes);
                cmd.Parameters.AddWithValue("@error_message", (object?)item.ErrorMessage ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@completed_at", item.CompletedAt.HasValue ? item.CompletedAt.Value.ToString("o") : DBNull.Value);

                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] UpdateQueueItem failed: {ex.Message}");
            }
        }

        public void DeleteQueueItem(long id)
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM queue_items WHERE id = @id;";
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] DeleteQueueItem failed: {ex.Message}");
            }
        }

        public void ClearQueue()
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM queue_items;";
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] ClearQueue failed: {ex.Message}");
            }
        }

        public List<QueueItem> LoadPendingQueueItems()
        {
            var list = new List<QueueItem>();
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                // Load unfinished (Waiting, Processing, Paused) or all items
                cmd.CommandText = "SELECT * FROM queue_items WHERE status IN (0, 1, 5) ORDER BY id ASC;";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var item = ReadQueueItem(reader);
                    // Reset Processing status to Waiting on app restart so user can resume
                    if (item.Status == QueueStatus.Processing)
                    {
                        item.Status = QueueStatus.Waiting;
                    }
                    list.Add(item);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] LoadPendingQueueItems failed: {ex.Message}");
            }
            return list;
        }

        public List<QueueItem> LoadAllQueueItems()
        {
            var list = new List<QueueItem>();
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM queue_items ORDER BY id ASC;";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(ReadQueueItem(reader));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] LoadAllQueueItems failed: {ex.Message}");
            }
            return list;
        }

        private QueueItem ReadQueueItem(SqliteDataReader reader)
        {
            var item = new QueueItem
            {
                Id = reader.GetInt64(reader.GetOrdinal("id")),
                InputFilePath = reader.GetString(reader.GetOrdinal("input_path")),
                OutputFilePath = reader.GetString(reader.GetOrdinal("output_path")),
                Status = (QueueStatus)reader.GetInt32(reader.GetOrdinal("status")),
                ProgressPercentage = reader.GetDouble(reader.GetOrdinal("progress")),
                InputSizeBytes = reader.GetInt64(reader.GetOrdinal("input_size")),
                OutputSizeBytes = reader.GetInt64(reader.GetOrdinal("output_size")),
                DurationSeconds = reader.GetDouble(reader.GetOrdinal("duration_seconds")),
                ErrorMessage = reader.IsDBNull(reader.GetOrdinal("error_message")) ? string.Empty : reader.GetString(reader.GetOrdinal("error_message")),
                CreatedAt = DateTime.TryParse(reader.GetString(reader.GetOrdinal("created_at")), out var dt) ? dt : DateTime.UtcNow
            };

            if (!reader.IsDBNull(reader.GetOrdinal("completed_at")))
            {
                if (DateTime.TryParse(reader.GetString(reader.GetOrdinal("completed_at")), out var compDt))
                    item.CompletedAt = compDt;
            }

            try
            {
                string settingsJson = reader.GetString(reader.GetOrdinal("settings_json"));
                if (!string.IsNullOrWhiteSpace(settingsJson))
                {
                    var s = JsonSerializer.Deserialize<CompressionSettings>(settingsJson);
                    if (s != null) item.Settings = s;
                }
            }
            catch { }

            return item;
        }

        #endregion

        #region Compression History

        public void AddHistory(CompressionResult result, string settingsSummary)
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO compression_history (
                        input_path, output_path, input_size, output_size, saved_size, 
                        reduction_pct, duration_seconds, settings_summary, error_message, 
                        status, completed_at
                    ) VALUES (
                        @input_path, @output_path, @input_size, @output_size, @saved_size,
                        @reduction_pct, @duration_seconds, @settings_summary, @error_message,
                        @status, @completed_at
                    );
                ";

                cmd.Parameters.AddWithValue("@input_path", result.InputFilePath);
                cmd.Parameters.AddWithValue("@output_path", result.OutputFilePath);
                cmd.Parameters.AddWithValue("@input_size", result.InputSizeBytes);
                cmd.Parameters.AddWithValue("@output_size", result.OutputSizeBytes);
                cmd.Parameters.AddWithValue("@saved_size", result.SavedBytes);
                cmd.Parameters.AddWithValue("@reduction_pct", result.ReductionPercentage);
                cmd.Parameters.AddWithValue("@duration_seconds", result.Duration.TotalSeconds);
                cmd.Parameters.AddWithValue("@settings_summary", settingsSummary);
                cmd.Parameters.AddWithValue("@error_message", (object?)result.ErrorMessage ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@status", result.Success ? "Success" : (result.Cancelled ? "Cancelled" : "Failed"));
                cmd.Parameters.AddWithValue("@completed_at", DateTime.UtcNow.ToString("o"));

                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] AddHistory failed: {ex.Message}");
            }
        }

        public List<HistoryRecord> GetHistory(int limit = 100)
        {
            var list = new List<HistoryRecord>();
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM compression_history ORDER BY id DESC LIMIT @limit;";
                cmd.Parameters.AddWithValue("@limit", limit);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    list.Add(new HistoryRecord
                    {
                        Id = reader.GetInt64(reader.GetOrdinal("id")),
                        InputPath = reader.GetString(reader.GetOrdinal("input_path")),
                        OutputPath = reader.GetString(reader.GetOrdinal("output_path")),
                        InputSize = reader.GetInt64(reader.GetOrdinal("input_size")),
                        OutputSize = reader.GetInt64(reader.GetOrdinal("output_size")),
                        SavedSize = reader.GetInt64(reader.GetOrdinal("saved_size")),
                        ReductionPct = reader.GetDouble(reader.GetOrdinal("reduction_pct")),
                        DurationSeconds = reader.GetDouble(reader.GetOrdinal("duration_seconds")),
                        SettingsSummary = reader.IsDBNull(reader.GetOrdinal("settings_summary")) ? "" : reader.GetString(reader.GetOrdinal("settings_summary")),
                        ErrorMessage = reader.IsDBNull(reader.GetOrdinal("error_message")) ? "" : reader.GetString(reader.GetOrdinal("error_message")),
                        Status = reader.GetString(reader.GetOrdinal("status")),
                        CompletedAt = DateTime.TryParse(reader.GetString(reader.GetOrdinal("completed_at")), out var dt) ? dt.ToLocalTime() : DateTime.Now
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] GetHistory failed: {ex.Message}");
            }
            return list;
        }

        public void ClearHistory()
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM compression_history;";
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] ClearHistory failed: {ex.Message}");
            }
        }

        #endregion

        #region Custom Presets

        public void SaveCustomPreset(string name, string description, CompressionSettings settings)
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO custom_presets (name, description, settings_json, created_at)
                    VALUES (@name, @description, @settings_json, @created_at)
                    ON CONFLICT(name) DO UPDATE SET
                        description = excluded.description,
                        settings_json = excluded.settings_json;
                ";

                string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                cmd.Parameters.AddWithValue("@name", name);
                cmd.Parameters.AddWithValue("@description", description);
                cmd.Parameters.AddWithValue("@settings_json", json);
                cmd.Parameters.AddWithValue("@created_at", DateTime.UtcNow.ToString("o"));

                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] SaveCustomPreset failed: {ex.Message}");
            }
        }

        public List<PresetItem> LoadCustomPresets()
        {
            var list = new List<PresetItem>();
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM custom_presets ORDER BY name ASC;";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string name = reader.GetString(reader.GetOrdinal("name"));
                    string desc = reader.IsDBNull(reader.GetOrdinal("description")) ? "" : reader.GetString(reader.GetOrdinal("description"));
                    string json = reader.GetString(reader.GetOrdinal("settings_json"));
                    var settings = JsonSerializer.Deserialize<CompressionSettings>(json);

                    if (settings != null)
                    {
                        list.Add(new PresetItem
                        {
                            Name = name,
                            Description = desc,
                            Settings = settings
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] LoadCustomPresets failed: {ex.Message}");
            }
            return list;
        }

        public void DeleteCustomPreset(string name)
        {
            try
            {
                using var conn = GetConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM custom_presets WHERE name = @name;";
                cmd.Parameters.AddWithValue("@name", name);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Database] DeleteCustomPreset failed: {ex.Message}");
            }
        }

        #endregion
    }

    public class HistoryRecord
    {
        public long Id { get; set; }
        public string InputPath { get; set; } = string.Empty;
        public string OutputPath { get; set; } = string.Empty;
        public string FileName => Path.GetFileName(InputPath);
        public long InputSize { get; set; }
        public long OutputSize { get; set; }
        public long SavedSize { get; set; }
        public double ReductionPct { get; set; }
        public double DurationSeconds { get; set; }
        public string SettingsSummary { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public string Status { get; set; } = "Success";
        public DateTime CompletedAt { get; set; }

        public string FormattedInputSize => Helpers.FileSizeHelper.FormatBytes(InputSize);
        public string FormattedOutputSize => Helpers.FileSizeHelper.FormatBytes(OutputSize);
        public string FormattedSavedSize => Helpers.FileSizeHelper.FormatBytes(SavedSize);
        public string FormattedReduction => $"{ReductionPct:0.0}%";
        public string FormattedDuration => Helpers.FileSizeHelper.FormatTime(TimeSpan.FromSeconds(DurationSeconds));
    }
}
