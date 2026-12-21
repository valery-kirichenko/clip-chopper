using ClipChopper.Configuration;

namespace ClipChopper.FFmpegSetup;

public sealed class FFmpegReady : FFmpegStartup
{
    public SettingsFile File { get; }
    public AppSettings Settings { get; }
    public string Folder { get; }

    internal FFmpegReady(SettingsFile file, AppSettings settings, string folder)
    {
        File = file;
        Settings = settings;
        Folder = folder;
    }
}
