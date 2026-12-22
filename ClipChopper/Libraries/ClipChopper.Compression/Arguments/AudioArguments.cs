using System;
using System.Collections.Generic;
using System.Linq;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Compression.Arguments;

public static class AudioArguments
{
    public static string Build(AudioSelection selection, IReadOnlyList<int> audioStreams)
        => Build(selection, audioStreams, VideoExtension.Mp4);

    public static string Build(AudioSelection selection, IReadOnlyList<int> audioStreams, VideoExtension container)
    {
        var encoder = new ContainerRules(container).MixEncoder;
        switch (selection.Mode)
        {
            case AudioMode.Mix when selection.StreamIndices == null:
                return MixAll(audioStreams.Count, encoder);
            case AudioMode.Copy:
                return audioStreams.Count == 0 ? "-an" : "-map 0:a -c:a copy";
            case AudioMode.Selected:
            case AudioMode.Mix:
                if (selection.StreamIndices is not { Count: > 0 } indices)
                {
                    return "-an";
                }

                if (indices.Any(index => index < 0 || !audioStreams.Contains(index)))
                {
                    throw new InvalidOperationException("Choose audio tracks from the current file.");
                }

                var streams = indices.Distinct().Order().Select(index => $"0:{index}").ToArray();
                if (selection.Mode == AudioMode.Mix)
                {
                    return Mix(streams, encoder);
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
        return MixAll(trackCount, new ContainerRules(VideoExtension.Mp4).MixEncoder);
    }

    private static string MixAll(int count, string encoder) =>
        Mix(Enumerable.Range(0, count).Select(index => $"0:a:{index}").ToArray(), encoder);

    private static string Mix(string[] streams, string encoder)
    {
        if (streams.Length == 0)
        {
            return "-an";
        }

        if (streams.Length == 1)
        {
            return $"-map {streams[0]} -c:a {encoder}";
        }

        var inputs = string.Concat(streams.Select(stream => $"[{stream}]"));
        return $"-filter_complex \"{inputs}amix=inputs={streams.Length}:duration=longest[mix]\" -map \"[mix]\" -c:a {encoder}";
    }
}
