using System;
using System.Collections.Generic;
using System.Linq;
using ClipChopper.Compression.Arguments;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using FFMpegCore;

namespace ClipChopper.Editing.Encoding;

internal sealed record ShareInput(int VideoIndex, long? VideoBitrate, VideoExtension Container, string AudioOptions)
{
    internal static ShareInput FromRecording(
        IMediaAnalysis media,
        VideoSettings profile,
        AudioSelection audio,
        VideoExtension container,
        IReadOnlySet<string> audioEncoders
    )
    {
        var video = media.PrimaryVideoStream ?? throw new InvalidOperationException("The source has no video stream.");
        var rules = new ContainerRules(container);
        if (profile.Reencode)
        {
            rules.CheckEncoder(profile.Encoder);
            if (!profile.IsValid())
            {
                throw new InvalidOperationException("Choose a valid video profile on the Video tab.");
            }
        }
        else if (rules.VideoCopyError(video.CodecName) is { } error)
        {
            throw new InvalidOperationException($"{error} Choose another file type or re-encode the video.");
        }

        var indices = media.AudioStreams.Select(stream => stream.Index).ToArray();
        var options = AudioArguments.Build(audio, indices, container);
        var selected = media.AudioStreams.Where(stream => audio.Includes(stream.Index));
        if (audio.Mode == AudioMode.Mix)
        {
            if (selected.Any() && !audioEncoders.Contains(rules.MixEncoder))
            {
                throw new InvalidOperationException(
                    $"The {rules.MixFormat} encoder {rules.MixEncoder} is unavailable. Choose compatible audio tracks to copy or another file type."
                );
            }
        }
        else
        {
            foreach (var track in selected)
            {
                rules.CheckAudioCopy(track.CodecName, canMix: true);
            }
        }
        return new ShareInput(video.Index, video.BitRate, container, options);
    }
}
