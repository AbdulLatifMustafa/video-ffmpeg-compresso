using System;

namespace FFmpegVideoCompressor.Helpers
{
    public static class FileSizeHelper
    {
        private static readonly string[] SizeSuffixes = { "B", "KB", "MB", "GB", "TB" };

        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "-" + FormatBytes(-bytes);
            if (bytes == 0) return "0 B";

            int mag = (int)Math.Log(bytes, 1024);
            if (mag >= SizeSuffixes.Length) mag = SizeSuffixes.Length - 1;

            decimal adjustedSize = (decimal)bytes / (1L << (mag * 10));
            return string.Format("{0:n2} {1}", adjustedSize, SizeSuffixes[mag]);
        }

        public static double CalculateReduction(long originalBytes, long compressedBytes)
        {
            if (originalBytes <= 0) return 0;
            long saved = originalBytes - compressedBytes;
            if (saved <= 0) return 0;
            return ((double)saved / originalBytes) * 100.0;
        }

        public static string FormatTime(TimeSpan span)
        {
            if (span.TotalHours >= 1)
                return span.ToString(@"hh\:mm\:ss");
            return span.ToString(@"mm\:ss");
        }
    }
}
