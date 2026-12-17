using System;
using System.Collections.Generic;
using System.Linq;
using ClipChopper.Domain;

namespace ClipChopper.Compression
{
    public static class AudioArguments
    {
        public static string Build(AudioSelection selection, IReadOnlyList<int> audioStreams)
        {
            switch (selection.Mode)
            {
                case AudioMode.Mix:
                    return MixToAac(audioStreams.Count);
                case AudioMode.Copy:
                    return audioStreams.Count == 0 ? "-an" : "-map 0:a -c:a copy";
                case AudioMode.Selected:
                    if (selection.StreamIndices.Count == 0)
                    {
                        return "-an";
                    }

                    if (selection.StreamIndices.Any(index => index < 0 || !audioStreams.Contains(index)))
                    {
                        throw new InvalidOperationException("Choose audio tracks from the current file.");
                    }

                    var maps = selection.StreamIndices.Distinct().Order().Select(index => $"-map 0:{index}");
                    return string.Join(" ", maps) + " -c:a copy";
                default:
                    throw new ArgumentOutOfRangeException(nameof(selection));
            }
        }

        public static string MixToAac(int trackCount)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(trackCount);
            if (trackCount == 0)
            {
                return "-an";
            }

            if (trackCount == 1)
            {
                return "-map 0:a:0 -c:a aac";
            }

            var inputs = string.Concat(Enumerable.Range(0, trackCount).Select(index => $"[0:a:{index}]"));
            return $"-filter_complex \"{inputs}amix=inputs={trackCount}:duration=longest[mix]\" -map \"[mix]\" -c:a aac";
        }
    }
}
