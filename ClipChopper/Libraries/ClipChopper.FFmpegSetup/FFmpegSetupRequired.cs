using System;
using System.Threading.Tasks;
using ClipChopper.Configuration;

namespace ClipChopper.FFmpegSetup;

public sealed record FFmpegSetupRequired : FFmpegStartup
{
    public AppearanceSettings Appearance { get; }
    public FFmpegSettings? Settings { get; }
    public string? Folder { get; }
    public FFmpegRecovery Recovery { get; }
    public bool CanRetry { get; }
    public bool CanInstall => Recovery is FFmpegRecovery.Install or FFmpegRecovery.CheckInstallation;

    public Task<Version> InstallAsync(FFmpegDownloader download, IProgress<FFmpegDownloadProgress> progress)
    {
        if (!CanInstall || Settings == null || Folder == null)
        {
            throw new InvalidOperationException("Automatic setup is unavailable.");
        }

        return download.InstallAsync(Settings.DownloadVersion, Folder, progress);
    }

    internal FFmpegSetupRequired(FFmpegInstallation? installation, string? failedFolder, bool retry, AppearanceSettings appearance)
    {
        Appearance = appearance;
        Settings = installation?.Settings;
        Folder = failedFolder ?? installation?.InstallFolder;
        // Flyleaf can leave native libraries loaded after a failed start. A retry needs a new process.
        CanRetry = failedFolder == null;
        Recovery = installation switch
        {
            null => FFmpegRecovery.RepairSettings,
            _ when Folder == null => FFmpegRecovery.RepairSettings,
            _ when failedFolder != null && failedFolder == Settings?.ExistingFolder => FFmpegRecovery.RemoveSavedFolder,
            _ when failedFolder != null && failedFolder == installation.MachineFolder => FFmpegRecovery.RepairMachineBuild,
            _ when failedFolder != null => FFmpegRecovery.ReplaceFiles,
            { UserFolder: null } => FFmpegRecovery.ManualInstall,
            _ when retry => FFmpegRecovery.CheckInstallation,
            _ => FFmpegRecovery.Install,
        };
    }
}
