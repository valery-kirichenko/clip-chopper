using System;
using System.Collections.Generic;
using System.Linq;

namespace ClipChopper.Domain;

/// <summary>One of the encoders the app can configure, with its codec and preset family.</summary>
public sealed record VideoEncoder
{
    private enum Family { X26x, Vpx, Nvenc }

    private readonly Family _family;

    private VideoEncoder(string name, string displayName, VideoCodec codec, Family family)
    {
        Name = name;
        DisplayName = displayName;
        Codec = codec;
        _family = family;
    }

    public static VideoEncoder X264 { get; } = new("libx264", "H.264 (CPU)", VideoCodec.H264, Family.X26x);
    public static VideoEncoder X265 { get; } = new("libx265", "H.265 / HEVC (CPU)", VideoCodec.Hevc, Family.X26x);
    public static VideoEncoder Vp9 { get; } = new("libvpx-vp9", "VP9 (CPU)", VideoCodec.Vp9, Family.Vpx);
    public static VideoEncoder H264Nvenc { get; } = new("h264_nvenc", "H.264 (NVIDIA)", VideoCodec.H264, Family.Nvenc);
    public static VideoEncoder HevcNvenc { get; } = new("hevc_nvenc", "H.265 / HEVC (NVIDIA)", VideoCodec.Hevc, Family.Nvenc);
    public static VideoEncoder Av1Nvenc { get; } = new("av1_nvenc", "AV1 (NVIDIA)", VideoCodec.Av1, Family.Nvenc);
    public static IReadOnlyList<VideoEncoder> All { get; } = [X264, X265, Vp9, H264Nvenc, HevcNvenc, Av1Nvenc];

    /// <summary>The exact identifier used by FFmpeg and settings.json.</summary>
    public string Name { get; }
    public string DisplayName { get; }
    public VideoCodec Codec { get; }
    public bool IsSoftware => _family != Family.Nvenc;
    public string PresetOption => _family == Family.Vpx ? "-cpu-used" : "-preset";

    public IReadOnlyList<string> Presets => _family switch
    {
        Family.X26x => VideoSettings.CpuPresets,
        Family.Vpx => ["5", "4", "3", "2", "1", "0"],
        Family.Nvenc => VideoSettings.NvencPresets,
        _ => throw new InvalidOperationException(),
    };

    public string DefaultPreset(VideoPresets presets) => _family switch
    {
        Family.X26x => presets.Cpu,
        Family.Vpx => "4",
        Family.Nvenc => presets.Nvenc,
        _ => throw new InvalidOperationException(),
    };

    public static VideoEncoder? FromName(string? name) => All.FirstOrDefault(encoder => encoder.Name == name);
}
