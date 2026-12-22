using System;
using System.Collections.Generic;
using System.IO;

namespace FFmpegVideoCompressor.Helpers
{
    /// <summary>
    /// Centralized video file extension definitions and validation helpers.
    /// </summary>
    public static class MediaFileHelper
    {
        public const string VideoFileFilter =
            "Video Files (*.mp4;*.mkv;*.mov;*.avi;*.webm;*.flv;*.ts;*.m4v;*.wmv;*.3gp)|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.flv;*.ts;*.m4v;*.wmv;*.3gp|All Files (*.*)|*.*";

        public static readonly IReadOnlySet<string> SupportedExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".mp4", ".mkv", ".mov", ".avi", ".webm", ".flv", ".ts", ".m4v", ".wmv", ".3gp"
            };

        public static bool IsVideoFile(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            return SupportedExtensions.Contains(Path.GetExtension(path));
        }
    }
}
