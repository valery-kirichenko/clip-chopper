using System.Reflection;
using ClipChopper.Configuration;

namespace ClipChopper.WinUIApp.UiTests.Driver;

public static class TestPaths
{
    public static string AppExePath { get; } = ReadMetadata(nameof(AppExePath));

    public static string AppDirectory { get; } = Path.GetDirectoryName(AppExePath)
        ?? throw new InvalidOperationException($"The app path has no parent directory: {AppExePath}");

    public static string FFmpegDirectory { get; } = SettingsPaths.GetFFmpegDirectory(AppDirectory);

    public static string ArtifactsDir { get; } = ReadMetadata(nameof(ArtifactsDir));

    public static string TestProjectDir { get; } = ReadMetadata(nameof(TestProjectDir));

    private static string ReadMetadata(string key)
    {
        return typeof(TestPaths).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(attribute => attribute.Key == key)?.Value
            ?? throw new InvalidOperationException($"The test assembly has no value for {key}.");
    }
}
