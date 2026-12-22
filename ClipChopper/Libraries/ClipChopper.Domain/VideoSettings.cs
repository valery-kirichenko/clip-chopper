using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClipChopper.Domain.Media;

namespace ClipChopper.Domain;

public sealed record VideoSettings(bool Reencode, VideoEncoder Encoder)
{
    public VideoEncoder Encoder { get; private init; } = Encoder ?? throw new ArgumentNullException(nameof(Encoder));
    public const string Source = "Source";

    internal static readonly IReadOnlyList<string> CpuPresets =
    [
        "ultrafast", "superfast", "veryfast", "faster", "fast",
        "medium", "slow", "slower", "veryslow", "placebo",
    ];

    internal static readonly IReadOnlyList<string> NvencPresets = ["p1", "p2", "p3", "p4", "p5", "p6", "p7"];

    // The startup probe compares these identifiers with the FFmpeg encoder listing.
    public static IReadOnlyList<string> SoftwareEncoders { get; } = [.. VideoEncoder.All.Where(e => e.IsSoftware).Select(e => e.Name)];
    public static IReadOnlyList<string> Encoders { get; } = [.. VideoEncoder.All.Select(e => e.Name)];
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

    public VideoSettings WithEncoder(VideoEncoder encoder, VideoPresets presets)
    {
        ArgumentNullException.ThrowIfNull(encoder);
        var preset = encoder.Presets.Contains(Preset) ? Preset : encoder.DefaultPreset(presets);
        return this with { Encoder = encoder, Preset = preset };
    }

    public bool NeedsSourceBitrate() => Reencode && BitrateKbps == null;

    public bool IsValid()
    {
        return Encoder.Presets.Contains(Preset)
            && HeightError() == null
            && FrameRateError() == null
            && BitrateError() == null;
    }
}
