namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal static class EditorExit
{
    public static void Check(int processId, int exitCode, string? settingsDirectory, string artifactsDirectory)
    {
        if (exitCode != 0)
        {
            throw Failure(processId, exitCode, settingsDirectory, artifactsDirectory);
        }
    }

    public static InvalidOperationException Failure(int processId, int exitCode, string? settingsDirectory, string artifactsDirectory)
    {
        if (settingsDirectory != null)
        {
            var destination = Path.Combine(artifactsDirectory, $"editor-{processId}-{Guid.NewGuid():N}");
            CopyLog(settingsDirectory, destination, "crash.log");
            CopyLog(settingsDirectory, destination, Path.Combine("logs", "operations.log"));
        }

        return new InvalidOperationException($"Editor PID {processId} exited with code {exitCode} (0x{exitCode:X8}).");
    }

    private static void CopyLog(string settingsDirectory, string destination, string relativePath)
    {
        try
        {
            var source = Path.Combine(settingsDirectory, relativePath);
            if (!File.Exists(source) || IsLink(settingsDirectory) || IsLink(Path.GetDirectoryName(source)!) || IsLink(source))
            {
                return;
            }

            var copy = Path.Combine(destination, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(source, copy);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A missing or locked log must not hide the exit or block the other copy.
        }
    }

    private static bool IsLink(string path) => File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
}
