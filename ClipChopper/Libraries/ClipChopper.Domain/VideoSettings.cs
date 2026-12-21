using System;
using System.Collections.Generic;
using System.Linq;

namespace ClipChopper.Domain;

public sealed record VideoSettings(bool Reencode, string Encoder)
{
    internal static readonly IReadOnlyList<string> CpuPresets =
    [
        "ultrafast", "superfast", "veryfast", "faster", "fast",
        "medium", "slow", "slower", "veryslow", "placebo",
    ];

    internal static readonly IReadOnlyList<string> NvencPresets = ["p1", "p2", "p3", "p4", "p5", "p6", "p7"];

    public static IReadOnlyList<string> SoftwareEncoders { get; } = ["libx264", "libx265", "libvpx-vp9"];
    public static IReadOnlyList<string> Encoders { get; } = [.. SoftwareEncoders, "h264_nvenc", "hevc_nvenc", "av1_nvenc"];
    public static IReadOnlyList<int> Heights { get; } = [360, 480, 720, 1080, 1440, 2160];
    public static IReadOnlyList<int> FrameRates { get; } = [24, 25, 30, 50, 60, 120];
    public static IReadOnlyList<int> BitratesKbps { get; } = [1_000, 2_500, 5_000, 8_000, 10_000, 15_000, 20_000, 40_000];

    public string? Preset { get; set; }
    public int? Height { get; set; }
    public int? FrameRate { get; set; }
    public int? BitrateKbps { get; set; }

    public VideoSettings WithEncoder(string encoder, VideoPresets presets)
    {
        var preset = PresetsFor(encoder).Contains(Preset) ? Preset : presets.For(encoder);
        return this with { Encoder = encoder, Preset = preset };
    }

    public bool NeedsSourceBitrate() => Reencode && BitrateKbps == null;

    public static IReadOnlyList<string> PresetsFor(string encoder)
    {
        if (encoder == "libvpx-vp9")
        {
            return ["5", "4", "3", "2", "1", "0"];
        }

        return IsNvenc(encoder) ? NvencPresets : CpuPresets;
    }

    public bool IsValid()
    {
        return Encoders.Contains(Encoder)
            && PresetsFor(Encoder).Contains(Preset)
            && (Height == null || Heights.Contains(Height.Value))
            && (FrameRate == null || FrameRates.Contains(FrameRate.Value))
            && (BitrateKbps == null || BitratesKbps.Contains(BitrateKbps.Value));
    }

    internal static bool IsNvenc(string encoder)
    {
        ArgumentNullException.ThrowIfNull(encoder);
        if (!Encoders.Contains(encoder))
        {
            throw new ArgumentOutOfRangeException(nameof(encoder));
        }

        return encoder.EndsWith("_nvenc", StringComparison.Ordinal);
    }
}
