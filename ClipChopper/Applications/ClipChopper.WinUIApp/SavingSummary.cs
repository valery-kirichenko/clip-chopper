using System;
using ClipChopper.Domain;

namespace ClipChopper.WinUIApp;

internal static class SavingSummary
{
    internal static string Folder(AdvancedSaveSettings settings) => settings.OutputFolder ?? "Same folder as the source video";

    internal static string EncoderLabel(string encoder) => encoder switch
    {
        "libx264" => "H.264 (CPU)",
        "libx265" => "H.265 / HEVC (CPU)",
        "libvpx-vp9" => "VP9 (CPU)",
        "h264_nvenc" => "H.264 (NVIDIA)",
        "hevc_nvenc" => "H.265 / HEVC (NVIDIA)",
        "av1_nvenc" => "AV1 (NVIDIA)",
        _ => encoder,
    };

    internal static string Profile(AdvancedSaveSettings settings)
    {
        var trim = $"Trim ({settings.OutputExtension?.Label ?? "source type"}) with all audio tracks";
        if (settings.Mode == SaveMode.Trim)
        {
            return trim;
        }

        var video = settings.Video;
        var size = video.Height is { } height ? $"{height}p" : "source size";
        var rate = video.FrameRate is { } fps ? $"{fps} fps" : "source frame rate";
        var bitrate = video.BitrateKbps is { } kbps ? $"{kbps} kbps" : "source bitrate";
        var audio = settings.Audio.Mode switch
        {
            AudioMode.Mix => "mix all tracks",
            AudioMode.Copy => "keep all tracks",
            AudioMode.Selected => "no audio",
            _ => throw new ArgumentOutOfRangeException(nameof(settings)),
        };
        var share = $"Compressed {settings.ShareExtension.Label} · {EncoderLabel(video.Encoder)} · {video.Preset} · {size} · {rate} · {bitrate} · {audio}";
        return settings.Mode == SaveMode.TrimAndShare ? $"{trim}\n{share}" : share;
    }
}
