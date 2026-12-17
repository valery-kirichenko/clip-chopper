using System;
using System.Collections.Generic;
using System.Globalization;
using ClipChopper.Domain;

namespace ClipChopper.Compression
{
    public static class VideoArguments
    {
        /// <summary>
        /// For the source bitrate option, supply the video stream bitrate in bits per second.
        /// </summary>
        public static string Build(VideoSettings settings, long? sourceBitrate = null)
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

            var bitrate = settings.BitrateKbps switch
            {
                int kbps => $"{kbps}k",
                null when sourceBitrate > 0 => sourceBitrate.Value.ToString(CultureInfo.InvariantCulture),
                _ => throw new ArgumentOutOfRangeException(nameof(sourceBitrate), "The source video bitrate is unknown. Choose a bitrate."),
            };

            var filters = new List<string>();
            if (settings.FrameRate is int fps)
            {
                // Output -r can extend a short clip by duplicating its last frames.
                filters.Add($"fps={fps}");
            }
            if (settings.Height is int height)
            {
                filters.Add($"scale=-2:{height}");
            }

            var filter = filters.Count == 0 ? "" : $" -vf {string.Join(",", filters)}";
            var tag = settings.Encoder is "hevc_nvenc" or "libx265" ? " -tag:v hvc1" : "";
            return $"-c:v {settings.Encoder}{tag} -preset {settings.Preset}{filter} -b:v {bitrate}";
        }
    }
}
