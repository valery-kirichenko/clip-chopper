using System.Collections.Generic;
using System.Linq;
using ClipChopper.Domain;

namespace ClipChopper.Editing
{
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

        internal AudioSelection AudioInTrim(AudioSelection selection)
        {
            if (selection.Mode != AudioMode.Selected)
            {
                return selection;
            }

            // ForTrim puts video first, then all audio tracks in player order.
            var indices = new Dictionary<int, int>();
            for (var position = 0; position < Audio.Count; position++)
            {
                indices.Add(Audio[position], Video.Count + position);
            }
            return selection with { StreamIndices = selection.StreamIndices.Select(id => indices[id]).ToArray() };
        }
    }
}
