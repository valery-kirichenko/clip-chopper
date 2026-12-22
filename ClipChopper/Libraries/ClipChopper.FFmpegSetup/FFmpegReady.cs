using ClipChopper.Configuration;

namespace ClipChopper.FFmpegSetup;

public sealed record FFmpegReady(SettingsFile File, AppSettings Settings, string Folder) : FFmpegStartup;
