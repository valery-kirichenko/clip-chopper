using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection.PortableExecutable;
using ClipChopper.Configuration;
using Raw = Flyleaf.FFmpeg.Raw;

namespace ClipChopper.FFmpegSetup
{
    public static class FFmpegBinaries
    {
        // The player bindings determine the native ABI, independently of the tested release.
        private static readonly string FormatLibrary = $"avformat-{Raw.LIBAVFORMAT_VERSION_MAJOR}.dll";

        private static readonly string[] Libraries =
        [
            $"avcodec-{Raw.LIBAVCODEC_VERSION_MAJOR}.dll",
            $"avdevice-{Raw.LIBAVDEVICE_VERSION_MAJOR}.dll",
            $"avfilter-{Raw.LIBAVFILTER_VERSION_MAJOR}.dll",
            FormatLibrary,
            $"avutil-{Raw.LIBAVUTIL_VERSION_MAJOR}.dll",
            $"swresample-{Raw.LIBSWRESAMPLE_VERSION_MAJOR}.dll",
            $"swscale-{Raw.LIBSWSCALE_VERSION_MAJOR}.dll",
        ];

        internal static IReadOnlyList<string> RequiredFiles { get; } =
            Array.AsReadOnly<string>([AppConstants.FFmpegExecutable, AppConstants.FFprobeExecutable, .. Libraries]);

        public static bool IsCompatible(string folder)
        {
            try
            {
                foreach (var library in Libraries)
                {
                    var path = Path.Combine(folder, library);
                    if (!File.Exists(path) || !IsNativeX64(path, library: true))
                    {
                        return false;
                    }

                    var version = FileVersionInfo.GetVersionInfo(path);
                    if (!string.IsNullOrEmpty(version.OriginalFilename) &&
                        !library.Equals(version.OriginalFilename, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }

                    if (version.FileMajorPart != 0 && !library.EndsWith($"-{version.FileMajorPart}.dll", StringComparison.Ordinal))
                    {
                        return false;
                    }
                }

                return IsCompatibleTool(folder, AppConstants.FFmpegExecutable) && IsCompatibleTool(folder, AppConstants.FFprobeExecutable);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or BadImageFormatException
                or ArgumentException or Win32Exception)
            {
                return false;
            }
        }

        private static bool IsCompatibleTool(string folder, string name)
        {
            // FFMpegCore checks the architecture subfolder before BinaryFolder.
            return !File.Exists(Path.Combine(folder, AppConstants.Architecture, name)) &&
                IsNativeX64(Path.Combine(folder, name), library: false);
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

            return library
                ? headers.PEHeader.ExportTableDirectory.Size > 0
                : ImportsFormatLibrary(image, headers.PEHeader.ImportTableDirectory);
        }

        private static bool ImportsFormatLibrary(PEReader image, DirectoryEntry imports)
        {
            // The shared tools lack version resources. Read their imports without running them.
            const int descriptorSize = 20;
            const int nameOffset = 12;
            if (imports.Size < descriptorSize)
            {
                return false;
            }

            var table = image.GetSectionData(imports.RelativeVirtualAddress).GetReader(0, imports.Size);
            while (table.RemainingBytes >= descriptorSize)
            {
                var next = table.Offset + descriptorSize;
                table.Offset += nameOffset;
                var nameAddress = table.ReadInt32();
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

                table.Offset = next;
            }

            return false;
        }
    }
}
