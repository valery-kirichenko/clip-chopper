using System;
using System.Collections.Generic;
using System.Linq;

namespace ClipChopper.WinUIApp
{
    internal sealed record AudioTrackMetadata(string? Name, string? Title, string? Language);

    internal static class AudioTrackLabel
    {
        private const string ShadowPlayPrefix = "SoundHandle / ";

        public static string Get(IReadOnlyList<AudioTrackMetadata> tracks, int streamIndex, int trackNumber)
        {
            var track = tracks.ElementAtOrDefault(streamIndex);
            var name = string.IsNullOrWhiteSpace(track?.Name) ? track?.Title : track.Name;
            if (string.IsNullOrWhiteSpace(name))
            {
                var suffix = string.IsNullOrWhiteSpace(track?.Language) ? "" : $" ({track.Language})";
                return $"Audio Track {trackNumber}{suffix}";
            }

            if (name.StartsWith(ShadowPlayPrefix, StringComparison.Ordinal))
            {
                name = name[ShadowPlayPrefix.Length..];
            }

            return name.Trim();
        }
    }
}
