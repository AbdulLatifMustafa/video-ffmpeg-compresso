using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace FFmpegVideoCompressor.Helpers
{
    public sealed class DependencyCheckResult
    {
        public string ExecutablePath { get; init; } = string.Empty;
        public List<string> MissingLibraries { get; init; } = new();
        public bool IsComplete => MissingLibraries.Count == 0;
    }

    /// <summary>
    /// Lightweight PE import-table inspector that detects missing DLL dependencies
    /// before Process.Start runs, preventing native Windows System Error popups.
    /// </summary>
    public static class PeDependencyChecker
    {
        private const ushort DosSignature = 0x5A4D;      // "MZ"
        private const uint PeSignature = 0x00004550;     // "PE\0\0"
        private const ushort Pe32Magic = 0x010B;
        private const ushort Pe32PlusMagic = 0x020B;
        private const int ImportDescriptorSize = 20;
        private const int MaxImportEntries = 512;

        private const uint SEM_FAILCRITICALERRORS = 0x0001;
        private const uint SEM_NOOPENFILEERRORBOX = 0x8000;

        [DllImport("kernel32.dll")]
        private static extern uint SetErrorMode(uint uMode);

        private readonly struct SectionHeader
        {
            public uint VirtualAddress { get; init; }
            public uint VirtualSize { get; init; }
            public uint RawAddress { get; init; }
            public uint RawSize { get; init; }
        }

        public static uint SuppressOsErrorDialogs()
        {
            return SetErrorMode(SEM_FAILCRITICALERRORS | SEM_NOOPENFILEERRORBOX);
        }

        public static void RestoreOsErrorDialogs(uint previousMode)
        {
            SetErrorMode(previousMode);
        }

        public static DependencyCheckResult CheckExecutable(string executablePath)
        {
            var result = new DependencyCheckResult { ExecutablePath = executablePath };

            if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
            {
                result.MissingLibraries.Add(Path.GetFileName(executablePath ?? "ffmpeg.exe"));
                return result;
            }

            try
            {
                byte[] data = File.ReadAllBytes(executablePath);
                var imports = ReadImportedDllNames(data, out bool is64Bit);
                if (imports.Count == 0)
                {
                    return result;
                }

                string exeDir = Path.GetDirectoryName(Path.GetFullPath(executablePath)) ?? string.Empty;
                var searchDirs = BuildSearchDirectories(exeDir, is64Bit);
                var checkedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (string dllName in imports)
                {
                    if (string.IsNullOrWhiteSpace(dllName) || !checkedSet.Add(dllName))
                        continue;

                    // Virtual Windows API-set forwarders are resolved internally by the OS loader
                    if (dllName.StartsWith("api-ms-win-", StringComparison.OrdinalIgnoreCase) ||
                        dllName.StartsWith("ext-ms-win-", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!DllExistsInSearchPath(dllName, searchDirs))
                    {
                        result.MissingLibraries.Add(dllName);
                    }
                }
            }
            catch
            {
                // If parsing fails for any unusual binary, let normal startup check handle it
            }

            return result;
        }

        private static List<string> ReadImportedDllNames(byte[] data, out bool is64Bit)
        {
            is64Bit = true;
            var dlls = new List<string>();

            if (data.Length < 64) return dlls;
            if (BitConverter.ToUInt16(data, 0) != DosSignature) return dlls;

            int peOffset = BitConverter.ToInt32(data, 0x3C);
            if (peOffset < 0 || peOffset + 24 > data.Length) return dlls;
            if (BitConverter.ToUInt32(data, peOffset) != PeSignature) return dlls;

            ushort numSections = BitConverter.ToUInt16(data, peOffset + 6);
            ushort optionalHeaderSize = BitConverter.ToUInt16(data, peOffset + 20);
            int optOffset = peOffset + 24;

            if (optOffset + optionalHeaderSize > data.Length || optionalHeaderSize < 112)
                return dlls;

            ushort magic = BitConverter.ToUInt16(data, optOffset);
            int importDirOffset;
            if (magic == Pe32PlusMagic)
            {
                is64Bit = true;
                importDirOffset = optOffset + 112 + 8; // DataDirectory[1]
            }
            else if (magic == Pe32Magic)
            {
                is64Bit = false;
                importDirOffset = optOffset + 96 + 8; // DataDirectory[1]
            }
            else
            {
                return dlls;
            }

            if (importDirOffset + 8 > data.Length) return dlls;

            uint importRva = BitConverter.ToUInt32(data, importDirOffset);
            if (importRva == 0) return dlls;

            int sectionTableOffset = optOffset + optionalHeaderSize;
            var sections = new SectionHeader[numSections];
            for (int i = 0; i < numSections; i++)
            {
                int secOff = sectionTableOffset + (i * 40);
                if (secOff + 40 > data.Length) break;

                sections[i] = new SectionHeader
                {
                    VirtualSize = BitConverter.ToUInt32(data, secOff + 8),
                    VirtualAddress = BitConverter.ToUInt32(data, secOff + 12),
                    RawSize = BitConverter.ToUInt32(data, secOff + 16),
                    RawAddress = BitConverter.ToUInt32(data, secOff + 20)
                };
            }

            int tableFileOffset = RvaToFileOffset(importRva, sections, data.Length);
            if (tableFileOffset < 0) return dlls;

            for (int i = 0; i < MaxImportEntries; i++)
            {
                int descOffset = tableFileOffset + (i * ImportDescriptorSize);
                if (descOffset + ImportDescriptorSize > data.Length) break;

                uint originalFirstThunk = BitConverter.ToUInt32(data, descOffset);
                uint nameRva = BitConverter.ToUInt32(data, descOffset + 12);
                uint firstThunk = BitConverter.ToUInt32(data, descOffset + 16);

                if (originalFirstThunk == 0 && nameRva == 0 && firstThunk == 0)
                    break;

                int nameOffset = RvaToFileOffset(nameRva, sections, data.Length);
                if (nameOffset < 0) continue;

                string name = ReadAsciiString(data, nameOffset);
                if (!string.IsNullOrWhiteSpace(name))
                    dlls.Add(name);
            }

            return dlls;
        }

        private static int RvaToFileOffset(uint rva, SectionHeader[] sections, int dataLength)
        {
            foreach (var sec in sections)
            {
                uint size = Math.Max(sec.VirtualSize, sec.RawSize);
                if (rva >= sec.VirtualAddress && rva < sec.VirtualAddress + size)
                {
                    long offset = sec.RawAddress + (rva - sec.VirtualAddress);
                    if (offset >= 0 && offset < dataLength)
                        return (int)offset;
                }
            }
            return -1;
        }

        private static string ReadAsciiString(byte[] data, int offset)
        {
            int end = offset;
            int maxEnd = Math.Min(data.Length, offset + 260);
            while (end < maxEnd && data[end] != 0)
                end++;

            return Encoding.ASCII.GetString(data, offset, end - offset);
        }

        private static List<string> BuildSearchDirectories(string exeDir, bool is64Bit)
        {
            var dirs = new List<string>();
            if (!string.IsNullOrWhiteSpace(exeDir))
                dirs.Add(exeDir);

            string sysDir = Environment.SystemDirectory;
            if (!string.IsNullOrWhiteSpace(sysDir))
                dirs.Add(sysDir);

            if (!is64Bit)
            {
                string wow64 = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
                if (!string.IsNullOrWhiteSpace(wow64))
                    dirs.Add(wow64);
            }

            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrWhiteSpace(winDir))
                dirs.Add(winDir);

            string? pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrWhiteSpace(pathEnv))
            {
                foreach (string raw in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                {
                    string trimmed = raw.Trim();
                    if (!string.IsNullOrWhiteSpace(trimmed))
                        dirs.Add(trimmed);
                }
            }

            return dirs;
        }

        private static bool DllExistsInSearchPath(string dllName, List<string> searchDirs)
        {
            foreach (string dir in searchDirs)
            {
                try
                {
                    if (File.Exists(Path.Combine(dir, dllName)))
                        return true;
                }
                catch { }
            }
            return false;
        }
    }
}
