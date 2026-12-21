using System;
using System.Collections.Generic;
using System.Linq;
using ClipChopper.Compression;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using FFMpegCore;

namespace ClipChopper.Editing;

public readonly record struct DataTrack(int Index, bool IsBinary);

public sealed record ClipStreams(
    IReadOnlyList<int> Video,
    IReadOnlyList<int> Audio,
    IReadOnlyList<int> Subtitles,
    IReadOnlyList<DataTrack> Data)
{
    internal int[] ForTrim(VideoExtension extension, IMediaAnalysis media, bool crop)
    {
        var rules = new ContainerRules(extension);
        if (Video.Count == 0)
        {
            throw new InvalidOperationException("Choose a recording with a video stream.");
        }

        foreach (var index in Video)
        {
            var stream = Find(index, "video");
            if (crop)
            {
                rules.CheckEncoder(EditorDefaults.CropEncoder);
            }
            else
            {
                rules.CheckVideo(stream.CodecName);
            }
        }
        foreach (var index in Audio)
        {
            rules.CheckAudioCopy(Find(index, "audio").CodecName, canMix: false);
        }
        foreach (var index in Subtitles)
        {
            rules.CheckSubtitleCopy(Find(index, "subtitle").CodecName);
        }

        var maps = Video.Concat(Audio).Concat(Subtitles).ToList();
        foreach (var track in Data)
        {
            var stream = Find(track.Index, "data");
            // MP4 rebuilds timecode from video metadata. Mapping the raw MOV timecode track fails.
            if (extension == VideoExtension.Mp4 && stream.CodecTagString == "tmcd")
            {
                continue;
            }

            if (extension != VideoExtension.Mov && !(extension == VideoExtension.Mp4 && track.IsBinary))
            {
                throw new InvalidOperationException($"Cannot copy data track {track.Index} to {extension.Label}. Choose MOV for the trim.");
            }
            maps.Add(track.Index);
        }
        return maps.ToArray();

        FFProbeStream Find(int index, string type) =>
            media.Raw.Streams.FirstOrDefault(stream => stream.Index == index && stream.CodecType == type)
                ?? throw new InvalidOperationException($"Cannot find {type} track {index}. Reopen the recording.");
    }
}
