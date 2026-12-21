using System;
using System.Security.Principal;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Logging;

namespace ClipChopper.FFmpegSetup;

public enum FFmpegRecovery
{
    Install,
    ManualInstall,
    RepairSettings,
    CheckInstallation,
    RemoveSavedFolder,
    RepairMachineBuild,
    ReplaceFiles,
}

public abstract record FFmpegStartup
{
    private FFmpegStartup()
    {
    }

    public sealed record Ready(SettingsFile File, AppSettings Settings, string Folder) : FFmpegStartup;

    public sealed record Setup : FFmpegStartup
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

        internal Setup(FFmpegInstallation? installation, string? failedFolder, bool retry, AppearanceSettings appearance)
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

    public static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static FFmpegStartup Start(SettingsPaths paths, bool elevated, Action<string> startEngine, OperationLog log) =>
        StartCore(paths, elevated, startEngine, retry: false, selectedFolder: null, log);

    public static FFmpegStartup Retry(SettingsPaths paths, bool elevated, Action<string> startEngine, OperationLog log) =>
        Retry(paths, elevated, startEngine, selectedFolder: null, log);

    public static FFmpegStartup Retry(
        SettingsPaths paths,
        bool elevated,
        Action<string> startEngine,
        string? selectedFolder,
        OperationLog log
    ) => StartCore(paths, elevated, startEngine, retry: true, selectedFolder, log);

    private static FFmpegStartup StartCore(
        SettingsPaths paths,
        bool elevated,
        Action<string> startEngine,
        bool retry,
        string? selectedFolder,
        OperationLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        // Retry must see repairs to settings.json and files copied into place.
        var file = new SettingsFile(paths.SettingsDirectory);
        var settings = file.Load(elevated, out var error);
        if (error != null || settings.FFmpegSettings == null)
        {
            log.Failed(Operation.SettingsLoad, FailureReason.InvalidSettings, error: error);
        }
        else
        {
            log.Succeeded(Operation.SettingsLoad);
        }
        var installation = settings.FFmpegSettings is { } ffmpeg
            ? FFmpegInstallation.ForProcess(ffmpeg, elevated, paths.FFmpegTestRoot, selectedFolder)
            : null;
        if (installation?.Find() is not { } folder)
        {
            log.Failed(Operation.FFmpegSetup, installation == null ? FailureReason.InvalidSettings : FailureReason.MissingBuild);
            return new Setup(installation, null, retry, settings.UserSettings.Appearance);
        }

        try
        {
            startEngine(folder);
        }
        catch (Exception exception)
        {
            log.Failed(Operation.FFmpegSetup, FailureReason.EngineLoad, error: exception);
            // Flyleaf wraps native load failures in Exception.
            return new Setup(installation, folder, retry, settings.UserSettings.Appearance);
        }

        if (!elevated && selectedFolder == folder)
        {
            file.TrySaveFFmpegFolder(folder);
        }

        log.Succeeded(Operation.FFmpegSetup);
        return new Ready(file, settings, folder);
    }
}
