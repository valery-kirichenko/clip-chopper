using System;
using System.IO;
using System.Security.Principal;
using ClipChopper.Configuration;

namespace ClipChopper.WinUIApp
{
    internal sealed record FFmpegInstallation(
        FFmpegSettings Settings,
        string? DeveloperFolder,
        string? UserFolder,
        string? MachineFolder)
    {
        internal const string TestRootVariable = "CLIPCHOPPER_UITEST_FFMPEG_ROOT";

        public string? InstallFolder => UserFolder ?? MachineFolder;

        internal static bool IsElevated()
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        public static FFmpegInstallation? ForCurrentProcess(bool uiTest)
        {
            var elevated = IsElevated();
            var testRoot = uiTest && !elevated ? Environment.GetEnvironmentVariable(TestRootVariable) : null;
            var settings = FFmpegSettings.Load(testRoot ?? AppContext.BaseDirectory);
            return settings == null ? null : ForProcess(settings, elevated, testRoot);
        }

        internal static FFmpegInstallation ForProcess(FFmpegSettings settings, bool elevated, string? testRoot)
        {
            if (!elevated && testRoot != null)
            {
                return new FFmpegInstallation(settings, null, Path.Combine(testRoot, settings.UserFolder), null);
            }

            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var developer = Path.Combine(AppContext.BaseDirectory, "FFmpeg");
            return new FFmpegInstallation(
                settings,
                File.Exists(Path.Combine(developer, "ffmpeg-version.txt")) ? developer : null,
                elevated || local.Length == 0 ? null : Path.Combine(local, settings.UserFolder),
                programFiles.Length == 0 ? null : Path.Combine(programFiles, settings.MachineFolder)
            );
        }

        public string? Find()
        {
            foreach (var folder in new[] { DeveloperFolder, UserFolder, MachineFolder })
            {
                if (folder != null && Path.IsPathFullyQualified(folder) && FFmpegBinaries.IsCompatible(folder))
                {
                    return folder;
                }
            }

            return null;
        }
    }
}
