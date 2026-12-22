using System;
using ClipChopper.Domain;
using ClipChopper.Domain.Selection;

namespace ClipChopper.WinUIApp.Formatting;

internal static class SavingSummary
{
    internal static string Folder(AdvancedSaveSettings settings) => settings.OutputFolder?.Label ?? "Choose a save folder.";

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
        var share = video.Reencode
            ? $"Compressed {settings.ShareExtension.Label} · {video.Encoder.DisplayName} · {video.Preset} · {size} · {rate} · {bitrate} · {audio}"
            : $"{settings.ShareExtension.Label} · Copy video · {audio}";
        return settings.Mode == SaveMode.TrimAndShare ? $"{trim}\n{share}" : share;
    }
}
