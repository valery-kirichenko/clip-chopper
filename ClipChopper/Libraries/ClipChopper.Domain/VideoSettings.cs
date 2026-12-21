using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ClipChopper.Domain;

public sealed record VideoSettings(bool Reencode, string Encoder)
{
    public const string Source = "Source";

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

    public VideoSettings WithValues(string height, string frameRate, string bitrateKbps) => this with
    {
        Height = ParseValue(height),
        FrameRate = ParseValue(frameRate),
        BitrateKbps = ParseValue(bitrateKbps),
    };

    public string? HeightError() => Height is int height && (height <= 0 || height % 2 != 0)
        ? "Use a positive even height."
        : null;

    public string? FrameRateError() => FrameRate is <= 0
        ? "Enter the frame rate in whole fps."
        : null;

    public string? BitrateError() => BitrateKbps is <= 0
        ? "Enter a valid bitrate in kbit/s."
        : null;

    private static int? ParseValue(string text)
    {
        if (text == Source)
        {
            return null;
        }

        // Zero keeps incomplete and overflowing edits invalid. Only Source can produce null.
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && !text.StartsWith('0')
            ? value
            : 0;
    }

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
            && HeightError() == null
            && FrameRateError() == null
            && BitrateError() == null;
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
