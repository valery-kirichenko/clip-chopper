using System;
using System.Security.Principal;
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
    private protected FFmpegStartup()
    {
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
            return new FFmpegSetupRequired(installation, null, retry, settings.UserSettings.Appearance);
        }

        try
        {
            startEngine(folder);
        }
        catch (Exception exception)
        {
            log.Failed(Operation.FFmpegSetup, FailureReason.EngineLoad, error: exception);
            // Flyleaf wraps native load failures in Exception.
            return new FFmpegSetupRequired(installation, folder, retry, settings.UserSettings.Appearance);
        }

        if (!elevated && selectedFolder == folder)
        {
            file.TrySaveFFmpegFolder(folder);
        }

        log.Succeeded(Operation.FFmpegSetup);
        return new FFmpegReady(file, settings, folder);
    }
}
