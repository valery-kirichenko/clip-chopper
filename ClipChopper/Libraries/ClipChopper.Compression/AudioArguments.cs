using System;
using System.Collections.Generic;
using System.Linq;
using ClipChopper.Domain;

namespace ClipChopper.Compression;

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
            case AudioMode.MixSelected:
                if (selection.StreamIndices.Count == 0)
                {
                    return "-an";
                }

                if (selection.StreamIndices.Any(index => index < 0 || !audioStreams.Contains(index)))
                {
                    throw new InvalidOperationException("Choose audio tracks from the current file.");
                }

                var streams = selection.StreamIndices.Distinct().Order().Select(index => $"0:{index}").ToArray();
                if (selection.Mode == AudioMode.MixSelected)
                {
                    return MixToAac(streams);
                }

                var maps = streams.Select(stream => $"-map {stream}");
                return string.Join(" ", maps) + " -c:a copy";
            default:
                throw new ArgumentOutOfRangeException(nameof(selection));
        }
    }

    public static string MixToAac(int trackCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(trackCount);
        return MixToAac(Enumerable.Range(0, trackCount).Select(index => $"0:a:{index}").ToArray());
    }

    private static string MixToAac(string[] streams)
    {
        if (streams.Length == 0)
        {
            return "-an";
        }

        if (streams.Length == 1)
        {
            return $"-map {streams[0]} -c:a aac";
        }

        var inputs = string.Concat(streams.Select(stream => $"[{stream}]"));
        return $"-filter_complex \"{inputs}amix=inputs={streams.Length}:duration=longest[mix]\" -map \"[mix]\" -c:a aac";
    }
}
