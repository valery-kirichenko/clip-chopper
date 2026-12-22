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
        if (FormatError(media, profile.Reencode ? profile.Encoder : null, audio, container) is { } error)
        {
            throw new InvalidOperationException(error);
        }
        if (profile.Reencode && !profile.IsValid())
        {
            throw new InvalidOperationException("Choose a valid video profile on the Video tab.");
        }

        var indices = media.AudioStreams.Select(stream => stream.Index).ToArray();
        var options = AudioArguments.Build(audio, indices, container);
        if (audio.Mode == AudioMode.Mix && media.AudioStreams.Any(stream => audio.Includes(stream.Index)) &&
            !audioEncoders.Contains(rules.MixEncoder))
        {
            throw new InvalidOperationException(
                $"The {rules.MixFormat} encoder {rules.MixEncoder} is unavailable. Choose compatible audio tracks to copy or another file type."
            );
        }
        return new ShareInput(video.Index, video.BitRate, container, options);
    }

    public static string? FormatError(IMediaAnalysis media, VideoEncoder? encoder, AudioSelection audio, VideoExtension container)
    {
        var rules = new ContainerRules(container);
        if (encoder != null)
        {
            if (rules.EncoderError(encoder) is { } error)
            {
                return error;
            }
        }
        else if (rules.VideoCopyError(media.PrimaryVideoStream?.CodecName) is { } error)
        {
            return $"{error} Choose another file type or re-encode the video.";
        }

        if (audio.Mode != AudioMode.Mix)
        {
            foreach (var track in media.AudioStreams.Where(track => audio.Includes(track.Index)))
            {
                if (rules.AudioCopyError(track.CodecName, canMix: true) is { } problem)
                {
                    return problem;
                }
            }
        }
        return null;
    }
}
