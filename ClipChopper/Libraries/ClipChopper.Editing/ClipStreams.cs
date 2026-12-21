using System.Collections.Generic;
using System.Linq;
using ClipChopper.Domain;

namespace ClipChopper.Editing;

public readonly record struct DataTrack(int Index, bool IsBinary);

public sealed record ClipStreams(
    IReadOnlyList<int> Video,
    IReadOnlyList<int> Audio,
    IReadOnlyList<int> Subtitles,
    IReadOnlyList<DataTrack> Data)
{
    internal IEnumerable<int> ForTrim(VideoExtension extension)
    {
        // MP4 rebuilds timecode from video metadata. Mapping the raw MOV timecode track fails.
        var data = Data.Where(track => extension == VideoExtension.Mov ||
            (extension == VideoExtension.Mp4 && track.IsBinary));
        return Video.Concat(Audio).Concat(Subtitles).Concat(data.Select(track => track.Index));
    }
}
