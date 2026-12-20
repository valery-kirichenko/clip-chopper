using System;
using System.IO;

namespace ClipChopper.Configuration;

public sealed record SettingsPaths(string? SettingsDirectory, string? FFmpegTestRoot)
{
    public static string DefaultFileHint => SettingsFile.GetPath(GetSettingsDirectory("%LOCALAPPDATA%"));

    public static SettingsPaths ForProcess(bool uiTest, bool elevated)
    {
        if (!uiTest)
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!Path.IsPathFullyQualified(local))
            {
                throw new InvalidOperationException("Windows did not provide an absolute path for local application data.");
            }

            return new SettingsPaths(GetSettingsDirectory(local), null);
        }

        // A test without an isolated folder must never use personal settings.
        if (elevated)
        {
            return new SettingsPaths(null, null);
        }

        var root = Environment.GetEnvironmentVariable(AppConstants.FFmpegTestRootVariable);
        var directory = root ?? Environment.GetEnvironmentVariable(AppConstants.SettingsTestRootVariable);
        return new SettingsPaths(directory, root);
    }

    public static string GetFFmpegDirectory(string appDirectory)
    {
        return Path.Combine(appDirectory, AppConstants.FFmpegDirectoryName);
    }

    internal static bool IsAbsoluteFolder(string path)
    {
        return Path.IsPathFullyQualified(path) && path.IndexOfAny(Path.GetInvalidPathChars()) < 0;
    }

    private static string GetSettingsDirectory(string local)
    {
        return Path.Combine(local, AppConstants.ProductName);
    }
}
