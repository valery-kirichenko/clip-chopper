using System;
using System.Collections.Generic;
using System.Linq;

namespace ClipChopper.Domain
{
    public sealed record VideoSettings
    {
        private const string DefaultEncoder = "hevc_nvenc";
        private const string DefaultNvencPreset = "p4";
        private const string DefaultCpuPreset = "medium";
        private const int DefaultBitrateKbps = 5_000;

        private static readonly IReadOnlyList<string> CpuPresets =
        [
            "ultrafast", "superfast", "veryfast", "faster", "fast",
            DefaultCpuPreset, "slow", "slower", "veryslow", "placebo",
        ];

        private static readonly IReadOnlyList<string> NvencPresets = ["p1", "p2", "p3", DefaultNvencPreset, "p5", "p6", "p7"];

        public static IReadOnlyList<string> Encoders { get; } = ["libx264", "libx265", "h264_nvenc", DefaultEncoder, "av1_nvenc"];
        public static IReadOnlyList<int> Heights { get; } = [360, 480, 720, 1080, 1440, 2160];
        public static IReadOnlyList<int> FrameRates { get; } = [24, 25, 30, 50, 60, 120];
        public static IReadOnlyList<int> BitratesKbps { get; } = [1_000, 2_500, DefaultBitrateKbps, 8_000, 10_000, 15_000, 20_000, 40_000];

        public bool Reencode { get; set; } = true;
        public string Encoder { get; set; } = DefaultEncoder;
        public string Preset { get; set; } = DefaultNvencPreset;
        public int? Height { get; set; }
        public int? FrameRate { get; set; }
        public int? BitrateKbps { get; set; } = DefaultBitrateKbps;

        public static IReadOnlyList<string> PresetsFor(string encoder)
        {
            return IsNvenc(encoder) ? NvencPresets : CpuPresets;
        }

        public static string DefaultPresetFor(string encoder)
        {
            return IsNvenc(encoder) ? DefaultNvencPreset : DefaultCpuPreset;
        }

        public bool IsValid()
        {
            return Encoders.Contains(Encoder)
                && PresetsFor(Encoder).Contains(Preset)
                && (Height == null || Heights.Contains(Height.Value))
                && (FrameRate == null || FrameRates.Contains(FrameRate.Value))
                && (BitrateKbps == null || BitratesKbps.Contains(BitrateKbps.Value));
        }

        private static bool IsNvenc(string encoder)
        {
            ArgumentNullException.ThrowIfNull(encoder);
            if (!Encoders.Contains(encoder))
            {
                throw new ArgumentOutOfRangeException(nameof(encoder));
            }

            return encoder.EndsWith("_nvenc", StringComparison.Ordinal);
        }
    }
}
