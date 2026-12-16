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
        public string? InstallFolder => UserFolder ?? MachineFolder;

        internal static bool IsElevated()
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        internal static FFmpegInstallation ForProcess(FFmpegSettings settings, bool elevated, string? testRoot, string? selectedFolder = null)
        {
            if (selectedFolder != null)
            {
                settings = settings with { ExistingFolder = selectedFolder };
            }

            if (elevated)
            {
                settings = settings with { ExistingFolder = null };
            }
            else if (testRoot != null)
            {
                if (settings.ExistingFolder is { } folder && !IsInsideTestRoot(testRoot, folder))
                {
                    settings = settings with { ExistingFolder = null };
                }

                return new FFmpegInstallation(settings, null, Path.Combine(testRoot, settings.UserFolder), null);
            }

            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var developer = SettingsPaths.GetFFmpegDirectory(AppContext.BaseDirectory);
            return new FFmpegInstallation(
                settings,
                File.Exists(Path.Combine(developer, AppConstants.FFmpegMarkerName)) ? developer : null,
                elevated || local.Length == 0 ? null : Path.Combine(local, settings.UserFolder),
                programFiles.Length == 0 ? null : Path.Combine(programFiles, settings.MachineFolder)
            );
        }

        public string? Find()
        {
            foreach (var folder in new[] { DeveloperFolder, Settings.ExistingFolder, UserFolder, MachineFolder })
            {
                if (folder != null && Path.IsPathFullyQualified(folder) && FFmpegBinaries.IsCompatible(folder))
                {
                    return folder;
                }
            }

            return null;
        }

        private static bool IsInsideTestRoot(string testRoot, string folder)
        {
            var relative = Path.GetRelativePath(testRoot, folder);
            return !Path.IsPathRooted(relative) &&
                relative != ".." &&
                !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
        }
    }
}
