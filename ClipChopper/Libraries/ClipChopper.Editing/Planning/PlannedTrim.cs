using System;
using System.Collections.Generic;
using System.Linq;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using FFMpegCore;

namespace ClipChopper.Editing.Planning;

internal sealed record PlannedTrim(IReadOnlyList<int> Streams, bool DuplicatesMain)
{
    public static PlannedTrim Create(AdvancedSaveSettings settings, ClipStreams streams,
        IMediaAnalysis media, VideoExtension type, bool crop)
    {
        if (settings.Mode == SaveMode.TrimAndShare)
        {
            streams = streams with { Audio = media.AudioStreams.Select(track => track.Index).ToArray() };
        }

        var trim = streams.ForTrim(type, media, crop);
        var duplicate = settings.Mode == SaveMode.TrimAndShare && !settings.Video.Reencode &&
            type == settings.ShareExtension && SameTracks(media, trim, settings.Audio);
        return new PlannedTrim(Array.AsReadOnly(trim), duplicate);
    }

    private static bool SameTracks(IMediaAnalysis media, int[] trim, AudioSelection selection)
    {
        // The extra trim can also carry subtitles, other video streams or camera data.
        var audio = media.AudioStreams.Select(track => track.Index);
        if (media.PrimaryVideoStream is not { } video || !trim.SequenceEqual(audio.Prepend(video.Index)))
        {
            return false;
        }
        if (media.AudioStreams.Count == 0)
        {
            return selection.StreamIndices is not { Count: > 0 };
        }

        return selection.Mode == AudioMode.Selected && selection.StreamIndices != null &&
            selection.StreamIndices.ToHashSet().SetEquals(audio);
    }
}
