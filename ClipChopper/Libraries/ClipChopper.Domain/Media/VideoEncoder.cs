using System;
using System.Collections.Generic;
using System.Linq;

namespace ClipChopper.Domain.Media;

/// <summary>One of the encoders the app can configure, with its codec and preset family.</summary>
public sealed record VideoEncoder
{
    private readonly VideoEncoderFamily _family;

    private VideoEncoder(string name, VideoCodec codec, VideoEncoderFamily family)
    {
        Name = name;
        Codec = codec;
        _family = family;
    }

    public static VideoEncoder X264 { get; } = new("libx264", VideoCodec.H264, VideoEncoderFamily.X26x);
    public static VideoEncoder X265 { get; } = new("libx265", VideoCodec.Hevc, VideoEncoderFamily.X26x);
    public static VideoEncoder Vp9 { get; } = new("libvpx-vp9", VideoCodec.Vp9, VideoEncoderFamily.Vpx);
    public static VideoEncoder H264Nvenc { get; } = new("h264_nvenc", VideoCodec.H264, VideoEncoderFamily.Nvenc);
    public static VideoEncoder HevcNvenc { get; } = new("hevc_nvenc", VideoCodec.Hevc, VideoEncoderFamily.Nvenc);
    public static VideoEncoder Av1Nvenc { get; } = new("av1_nvenc", VideoCodec.Av1, VideoEncoderFamily.Nvenc);
    public static IReadOnlyList<VideoEncoder> All { get; } = [X264, X265, Vp9, H264Nvenc, HevcNvenc, Av1Nvenc];

    /// <summary>The exact identifier used by FFmpeg and settings.json.</summary>
    public string Name { get; }
    public string DisplayName => $"{CodecDisplayName} ({(IsSoftware ? "CPU" : "NVIDIA")})";
    public string CodecDisplayName => Codec switch
    {
        VideoCodec.H264 => "H.264",
        VideoCodec.Hevc => "H.265 / HEVC",
        VideoCodec.Vp9 => "VP9",
        VideoCodec.Av1 => "AV1",
        _ => throw new InvalidOperationException(),
    };
    public VideoCodec Codec { get; }
    public bool IsSoftware => _family != VideoEncoderFamily.Nvenc;
    public string PresetOption => _family == VideoEncoderFamily.Vpx ? "-cpu-used" : "-preset";

    public IReadOnlyList<string> Presets => _family switch
    {
        VideoEncoderFamily.X26x => VideoSettings.CpuPresets,
        VideoEncoderFamily.Vpx => ["5", "4", "3", "2", "1", "0"],
        VideoEncoderFamily.Nvenc => VideoSettings.NvencPresets,
        _ => throw new InvalidOperationException(),
    };

    public string DefaultPreset(VideoPresets presets) => _family switch
    {
        VideoEncoderFamily.X26x => presets.Cpu,
        VideoEncoderFamily.Vpx => "4",
        VideoEncoderFamily.Nvenc => presets.Nvenc,
        _ => throw new InvalidOperationException(),
    };

    public static VideoEncoder? FromName(string? name) => All.FirstOrDefault(encoder => encoder.Name == name);
}
