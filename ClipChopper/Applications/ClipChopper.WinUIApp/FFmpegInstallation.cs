using System;
using System.Diagnostics;
using System.IO;
using System.Reflection.PortableExecutable;
using System.Security.Principal;

namespace ClipChopper.WinUIApp
{
    internal sealed record FFmpegInstallation(string? DeveloperFolder, string? UserFolder, string? MachineFolder)
    {
        internal const string TestRootVariable = "CLIPCHOPPER_UITEST_FFMPEG_ROOT";
        private const string FormatLibrary = "avformat-63.dll";

        private static readonly string[] Libraries =
        [
            "avcodec-63.dll",
            "avdevice-63.dll",
            "avfilter-12.dll",
            FormatLibrary,
            "avutil-61.dll",
            "swresample-7.dll",
            "swscale-10.dll",
        ];

        public static FFmpegInstallation ForCurrentProcess(bool uiTest)
        {
            using var identity = WindowsIdentity.GetCurrent();
            var elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            return ForProcess(elevated, uiTest ? Environment.GetEnvironmentVariable(TestRootVariable) : null);
        }

        internal static FFmpegInstallation ForProcess(bool elevated, string? testRoot)
        {
            if (!elevated && testRoot != null)
            {
                return new FFmpegInstallation(null, UserBin(testRoot), null);
            }

            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var developer = Path.Combine(AppContext.BaseDirectory, "FFmpeg");
            return new FFmpegInstallation(
                File.Exists(Path.Combine(developer, "ffmpeg-version.txt")) ? developer : null,
                elevated || local.Length == 0 ? null : UserBin(local),
                programFiles.Length == 0 ? null : Path.Combine(programFiles, "FFmpeg", "bin")
            );
        }

        public static string UserBin(string root) => Path.Combine(root, "ClipChopper", "FFmpeg", "bin");

        public string? Find()
        {
            foreach (var folder in new[] { DeveloperFolder, UserFolder, MachineFolder })
            {
                if (folder != null && Path.IsPathFullyQualified(folder) && IsCompatible(folder))
                {
                    return folder;
                }
            }

            return null;
        }

        private static bool IsCompatible(string folder)
        {
            try
            {
                // FFMpegCore checks the architecture subfolder before BinaryFolder.
                if (File.Exists(Path.Combine(folder, "x64", "ffmpeg.exe")) ||
                    File.Exists(Path.Combine(folder, "x64", "ffprobe.exe")))
                {
                    return false;
                }

                foreach (var library in Libraries)
                {
                    var path = Path.Combine(folder, library);
                    if (!File.Exists(path) || !IsNativeX64(path, library: true))
                    {
                        return false;
                    }

                    var version = FileVersionInfo.GetVersionInfo(path);
                    if (!string.IsNullOrEmpty(version.OriginalFilename) && !library.Equals(version.OriginalFilename, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }

                    if (version.FileMajorPart != 0 && !library.EndsWith($"-{version.FileMajorPart}.dll", StringComparison.Ordinal))
                    {
                        return false;
                    }
                }

                return IsNativeX64(Path.Combine(folder, "ffmpeg.exe"), library: false) &&
                    IsNativeX64(Path.Combine(folder, "ffprobe.exe"), library: false);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or BadImageFormatException or ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        private static bool IsNativeX64(string path, bool library)
        {
            using var file = File.OpenRead(path);
            using var image = new PEReader(file);
            var headers = image.PEHeaders;
            if (headers.CoffHeader.Machine != Machine.Amd64 || headers.PEHeader?.Magic != PEMagic.PE32Plus ||
                headers.CorHeader != null || headers.IsDll != library)
            {
                return false;
            }

            foreach (var section in headers.SectionHeaders)
            {
                if (section.PointerToRawData < 0 || section.SizeOfRawData < 0 || section.PointerToRawData > file.Length - section.SizeOfRawData)
                {
                    return false;
                }
            }

            if (library)
            {
                return headers.PEHeader.ExportTableDirectory.Size > 0;
            }

            // The shared tools have no version resource. Inspect their imports without running them.
            var imports = headers.PEHeader.ImportTableDirectory;
            if (imports.Size == 0)
            {
                return false;
            }

            var table = image.GetSectionData(imports.RelativeVirtualAddress).GetReader(0, imports.Size);
            const int descriptorSize = 20;
            const int nameOffset = 12;
            while (table.RemainingBytes >= descriptorSize)
            {
                table.Offset += nameOffset;
                var nameAddress = table.ReadInt32();
                table.Offset += descriptorSize - nameOffset - sizeof(int);
                if (nameAddress == 0)
                {
                    break;
                }

                var name = image.GetSectionData(nameAddress).GetReader();
                if (name.RemainingBytes > FormatLibrary.Length &&
                    name.ReadUTF8(FormatLibrary.Length).Equals(FormatLibrary, StringComparison.OrdinalIgnoreCase) &&
                    name.ReadByte() == 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
