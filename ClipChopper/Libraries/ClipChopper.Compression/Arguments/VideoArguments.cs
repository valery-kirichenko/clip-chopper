using System;
using System.Collections.Generic;
using System.Globalization;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Compression.Arguments;

public static class VideoArguments
{
    private const string ToneMapFormat = "nv12";

    public static IEnumerable<string> CropFilters(CropRegion area)
    {
        yield return $"crop={(int)Math.Round(area.Width)}:{(int)Math.Round(area.Height)}:{(int)Math.Round(area.X)}:{(int)Math.Round(area.Y)}";
        if (area.IsBt2020)
        {
            yield return "format=p010";
            yield return "hwupload";
            yield return $"tonemap_opencl=tonemap=hable:desat=0:threshold=0.2:format={ToneMapFormat}:range=pc:primaries=bt709:transfer=bt709:matrix=bt709";
            yield return "hwdownload";
            yield return $"format={ToneMapFormat}";
        }
    }

    public static string Build(VideoSettings settings) => Build(settings, sourceBitrate: null);

    public static string Build(VideoSettings settings, long? sourceBitrate) =>
        Build(settings, sourceBitrate, crop: null, VideoExtension.Mp4);

    /// <summary>
    /// For the source bitrate option, supply the video stream bitrate in bits per second.
    /// </summary>
    public static string Build(VideoSettings settings, long? sourceBitrate, CropRegion? crop, VideoExtension container)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Reencode)
        {
            return "-c:v copy";
        }

        if (!settings.IsValid())
        {
            throw new ArgumentException("Choose a valid encoder, preset, resolution, frame rate and bitrate.", nameof(settings));
        }

        new ContainerRules(container).CheckEncoder(settings.Encoder);
        var bitrate = settings.BitrateKbps switch
        {
            int kbps => $"{kbps}k",
            null when sourceBitrate > 0 => sourceBitrate.Value.ToString(CultureInfo.InvariantCulture),
            _ => throw new ArgumentOutOfRangeException(nameof(sourceBitrate), "The source video bitrate is unknown. Choose a bitrate."),
        };

        var filters = new List<string>();
        if (crop != null)
        {
            filters.AddRange(CropFilters(crop));
        }
        if (settings.FrameRate is int fps)
        {
            // Output -r can extend a short clip by duplicating its last frames.
            filters.Add($"fps={fps}");
        }
        if (settings.Height is int height)
        {
            filters.Add($"scale=-2:{height}");
        }

        var filter = filters.Count == 0 ? string.Empty : $" -vf {string.Join(",", filters)}";
        var encoder = settings.Encoder;
        var useTag = (container == VideoExtension.Mp4 || container == VideoExtension.Mov)
            && encoder.Codec == VideoCodec.Hevc;
        var tag = useTag ? " -tag:v hvc1" : string.Empty;
        return $"-c:v {encoder.Name}{tag} {encoder.PresetOption} {settings.Preset}{filter} -b:v {bitrate}";
    }
}
