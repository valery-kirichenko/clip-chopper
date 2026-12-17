using ClipChopper.Domain;

namespace ClipChopper.Configuration
{
    public sealed record AppSettings(
        FFmpegSettings? FFmpegSettings,
        UserSettings UserSettings,
        WindowSettings? WindowSettings,
        VideoSettings VideoSettings,
        VideoPresets VideoPresets,
        AudioSettings AudioSettings,
        ShareSettings ShareSettings,
        NamingSettings NamingSettings
    );
}
