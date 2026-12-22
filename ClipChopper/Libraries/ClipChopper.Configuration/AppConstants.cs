using System;
using System.Linq;
using System.Reflection;

namespace ClipChopper.Configuration;

public static class AppConstants
{
    public static string ProductName { get; } = typeof(AppConstants).Assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product
        ?? throw new InvalidOperationException("The product name is missing from the assembly.");
    public static string SettingsFileName { get; } = ReadMetadata(nameof(SettingsFileName));
    public static string ProjectRepository { get; } = ReadMetadata(nameof(ProjectRepository));
    public const string DisplayName = "Clip Chopper";
    public const string HistoryFileName = "ClipChopper.saves.jsonl";

    public const string FFmpegDirectoryName = "FFmpeg";
    public static string FFmpegRepository { get; } = ReadMetadata(nameof(FFmpegRepository));
    public static string FFmpegBuildPattern { get; } = ReadMetadata(nameof(FFmpegBuildPattern));
    public static string FFmpegReleases => $"https://github.com/{FFmpegRepository}/releases";
    public static TimeSpan EncoderCheckTimeout { get; } = TimeSpan.FromSeconds(5);
    public static TimeSpan FFmpegDownloadIdleTimeout { get; } = TimeSpan.FromSeconds(100);
    public static string FFmpegMarkerName { get; } = ReadMetadata(nameof(FFmpegMarkerName));
    public const string FFmpegExecutable = "ffmpeg.exe";
    public const string FFprobeExecutable = "ffprobe.exe";
    public const string Architecture = "x64";

    public const int FFmpegSetupWidth = 580;
    public const int FFmpegSetupHeight = 540;
    public const int UIRefreshInterval = 8;

    public const string FFmpegTestRootVariable = "CLIPCHOPPER_UITEST_FFMPEG_ROOT";
    public const string SettingsTestRootVariable = "CLIPCHOPPER_UITEST_SETTINGS_ROOT";
    public const string VisibleTestVariable = "CLIPCHOPPER_UITEST_VISIBLE";

    private static string ReadMetadata(string key)
    {
        return typeof(AppConstants).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(attribute => attribute.Key == key)?.Value
            ?? throw new InvalidOperationException($"The application is missing the build value for {key}.");
    }
}
