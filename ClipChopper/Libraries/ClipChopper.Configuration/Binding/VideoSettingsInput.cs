using ClipChopper.Domain;

namespace ClipChopper.Configuration.Binding;

internal sealed record VideoSettingsInput(bool Reencode, string? Encoder)
{
    public string? Preset { get; set; }
    public int? Height { get; set; }
    public int? FrameRate { get; set; }
    public int? BitrateKbps { get; set; }

    public static VideoSettingsInput FromProfile(VideoSettings video) => new(video.Reencode, video.Encoder.Name)
    {
        Preset = video.Preset,
        Height = video.Height,
        FrameRate = video.FrameRate,
        BitrateKbps = video.BitrateKbps,
    };
}
